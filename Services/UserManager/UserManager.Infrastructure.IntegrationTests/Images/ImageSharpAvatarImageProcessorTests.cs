using System.Buffers.Binary;
using Microsoft.Extensions.Logging.Abstractions;
using System.Text;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Metadata.Profiles.Exif;
using SixLabors.ImageSharp.Metadata.Profiles.Xmp;
using SixLabors.ImageSharp.PixelFormats;
using UserManager.Application.Avatars;
using UserManager.Application.Common;
using UserManager.Infrastructure.Images;

namespace UserManager.Infrastructure.IntegrationTests.Images;

public sealed class ImageSharpAvatarImageProcessorTests
{
    private readonly ImageSharpAvatarImageProcessor _processor = new(NullLogger<ImageSharpAvatarImageProcessor>.Instance);

    [Theory]
    [InlineData("png")]
    [InlineData("jpeg")]
    [InlineData("webp")]
    public async Task ProcessAsync_SupportedFormat_ReturnsWebp(string format)
    {
        // Arrange
        var input = Encode(NewImage(64, 32), format);

        // Act
        var result = await ProcessAsync(input);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(WebpFormat.Instance, Image.DetectFormat(result.Value!.Content));
    }

    [Fact]
    public async Task ProcessAsync_JpegWithGpsExif_OutputHasNoExif()
    {
        // Arrange
        using var image = NewImage(64, 32);
        var exif = new ExifProfile();
        exif.SetValue(ExifTag.GPSLatitudeRef, "S");
        exif.SetValue(ExifTag.GPSLatitude, [new Rational(23), new Rational(33), new Rational(1)]);
        image.Metadata.ExifProfile = exif;

        // Act
        var result = await ProcessAsync(Encode(image, "jpeg"));

        // Assert
        Assert.True(result.IsSuccess);
        var output = Image.Identify(result.Value!.Content);
        Assert.Null(output.Metadata.ExifProfile);
    }

    [Fact]
    public async Task ProcessAsync_JpegWithOrientation6_OutputIsRotated()
    {
        // Arrange
        using var image = NewImage(200, 100);
        var exif = new ExifProfile();
        exif.SetValue(ExifTag.Orientation, (ushort)6);
        image.Metadata.ExifProfile = exif;

        // Act
        var result = await ProcessAsync(Encode(image, "jpeg"));

        // Assert
        Assert.True(result.IsSuccess);
        var output = Image.Identify(result.Value!.Content);
        Assert.Equal((100, 200), (output.Width, output.Height));
    }

    [Theory]
    [InlineData(5000, 10)]
    [InlineData(10, 5000)]
    [InlineData(4097, 4096)]
    public async Task ProcessAsync_DimensionAboveLimit_FailsWithDimensionsMessage(int width, int height)
    {
        // Arrange
        var input = Encode(NewImage(width, height), "png");

        // Act
        var result = await ProcessAsync(input);

        // Assert
        AssertFileError(result, AvatarRules.DimensionsTooLarge);
    }

    [Fact]
    public async Task ProcessAsync_ExactlyAtDimensionLimit_Succeeds()
    {
        // Arrange
        var input = Encode(NewImage(4096, 4096), "png");

        // Act
        var result = await ProcessAsync(input);

        // Assert
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task ProcessAsync_ApngWithFrameLargerThanImage_FailsWithUnsupportedFormat()
    {
        // Arrange
        var png = Encode(NewImage(32, 32), "png");
        var animationControl = new byte[8];
        BinaryPrimitives.WriteInt32BigEndian(animationControl, 1);
        var frameControl = new byte[26];
        BinaryPrimitives.WriteInt32BigEndian(frameControl.AsSpan(4), 1000);
        BinaryPrimitives.WriteInt32BigEndian(frameControl.AsSpan(8), 1000);
        const int afterHeader = 8 + 4 + 4 + 13 + 4;
        byte[] input = [.. png[..afterHeader], .. PngChunk("acTL", animationControl), .. PngChunk("fcTL", frameControl), .. png[afterHeader..]];

        // Act
        var result = await ProcessAsync(input);

        // Assert
        AssertFileError(result, AvatarRules.UnsupportedFormat);
    }

    [Fact]
    public async Task ProcessAsync_AnimatedWebp_OutputHasOneFrame()
    {
        // Arrange
        using var image = NewImage(32, 32);
        image.Frames.AddFrame(NewImage(32, 32).Frames.RootFrame);

        // Act
        var result = await ProcessAsync(Encode(image, "webp"));

        // Assert
        Assert.True(result.IsSuccess);
        using var output = Image.Load(result.Value!.Content);
        Assert.Single(output.Frames);
    }

    [Fact]
    public async Task ProcessAsync_WebpWithExifAndXmp_OutputHasOnlyImageChunks()
    {
        // Arrange
        using var image = NewImage(32, 32);
        var exif = new ExifProfile();
        exif.SetValue(ExifTag.Copyright, "segredo");
        image.Metadata.ExifProfile = exif;
        image.Metadata.XmpProfile = new XmpProfile(Encoding.UTF8.GetBytes("<x:xmpmeta xmlns:x=\"adobe:ns:meta/\">segredo</x:xmpmeta>"));
        var input = Encode(image, "webp");
        Assert.Contains("EXIF", WebpChunks(input));

        // Act
        var result = await ProcessAsync(input);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.All(WebpChunks(result.Value!.Content), chunk => Assert.Contains(chunk, new[] { "VP8 ", "VP8L", "VP8X", "ALPH" }));
    }

    [Fact]
    public async Task ProcessAsync_StreamNotAtStart_ProcessesFromCurrentPosition()
    {
        // Arrange
        byte[] prefix = [1, 2, 3];
        using var stream = new MemoryStream([.. prefix, .. Encode(NewImage(16, 16), "png")]);
        stream.Position = prefix.Length;

        // Act
        var result = await _processor.ProcessAsync(stream, CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task ProcessAsync_HeaderDeclaringHugeImage_FailsWithoutDecoding()
    {
        // Arrange
        var input = PngHeaderOnly(width: 50_000, height: 50_000);

        // Act
        var result = await ProcessAsync(input);

        // Assert
        AssertFileError(result, AvatarRules.DimensionsTooLarge);
    }

    [Fact]
    public async Task ProcessAsync_Svg_FailsWithUnsupportedFormat()
    {
        // Arrange
        var input = Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\"><script>alert(1)</script></svg>");

        // Act
        var result = await ProcessAsync(input);

        // Assert
        AssertFileError(result, AvatarRules.UnsupportedFormat);
    }

    [Fact]
    public async Task ProcessAsync_Gif_FailsWithUnsupportedFormat()
    {
        // Arrange
        var input = Encode(NewImage(16, 16), "gif");

        // Act
        var result = await ProcessAsync(input);

        // Assert
        AssertFileError(result, AvatarRules.UnsupportedFormat);
    }

    [Fact]
    public async Task ProcessAsync_RandomBytes_FailsWithUnsupportedFormat()
    {
        // Arrange
        var input = new byte[1024];
        new Random(42).NextBytes(input);

        // Act
        var result = await ProcessAsync(input);

        // Assert
        AssertFileError(result, AvatarRules.UnsupportedFormat);
    }

    [Fact]
    public async Task ProcessAsync_TruncatedPng_FailsWithUnsupportedFormat()
    {
        // Arrange
        var png = Encode(NewImage(64, 64), "png");
        var input = png[..(png.Length / 2)];

        // Act
        var result = await ProcessAsync(input);

        // Assert
        AssertFileError(result, AvatarRules.UnsupportedFormat);
    }

    [Fact]
    public async Task ProcessAsync_Empty_FailsWithUnsupportedFormat()
    {
        // Act
        var result = await ProcessAsync([]);

        // Assert
        AssertFileError(result, AvatarRules.UnsupportedFormat);
    }

    [Fact]
    public async Task ProcessAsync_PngWithTrailingScript_OutputHasNoScript()
    {
        // Arrange
        var script = Encoding.ASCII.GetBytes("<script>alert(1)</script>");
        var input = Encode(NewImage(32, 32), "png").Concat(script).ToArray();

        // Act
        var result = await ProcessAsync(input);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.DoesNotContain("<script>", Encoding.ASCII.GetString(result.Value!.Content));
    }

    [Fact]
    public async Task ProcessAsync_LargeImage_IsResizedTo512()
    {
        // Arrange
        var input = Encode(NewImage(2000, 1000), "png");

        // Act
        var result = await ProcessAsync(input);

        // Assert
        var output = Image.Identify(result.Value!.Content);
        Assert.Equal((512, 256), (output.Width, output.Height));
    }

    [Fact]
    public async Task ProcessAsync_SmallImage_IsNotEnlarged()
    {
        // Arrange
        var input = Encode(NewImage(100, 50), "png");

        // Act
        var result = await ProcessAsync(input);

        // Assert
        var output = Image.Identify(result.Value!.Content);
        Assert.Equal((100, 50), (output.Width, output.Height));
    }

    private async Task<Result<ProcessedAvatar>> ProcessAsync(byte[] input)
    {
        using var stream = new MemoryStream(input);
        return await _processor.ProcessAsync(stream, CancellationToken.None);
    }

    private static void AssertFileError(Result<ProcessedAvatar> result, string message)
    {
        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorType.Validation, result.ErrorType);
        var error = Assert.Single(result.Errors);
        Assert.Equal((AvatarRules.FileField, message), (error.Property, error.Message));
    }

    private static Image<Rgba32> NewImage(int width, int height) => new(width, height, new Rgba32(200, 120, 40));

    private static byte[] Encode(Image image, string format)
    {
        using (image)
        using (var stream = new MemoryStream())
        {
            switch (format)
            {
                case "png": image.SaveAsPng(stream); break;
                case "jpeg": image.SaveAsJpeg(stream); break;
                case "webp": image.SaveAsWebp(stream); break;
                case "gif": image.SaveAsGif(stream); break;
                default: throw new ArgumentOutOfRangeException(nameof(format));
            }

            return stream.ToArray();
        }
    }

    private static byte[] PngHeaderOnly(int width, int height)
    {
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(0), width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        header[8] = 8;
        header[9] = 6;

        return [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, .. PngChunk("IHDR", header), .. PngChunk("IEND", [])];
    }

    private static byte[] PngChunk(string type, byte[] data)
    {
        byte[] typeAndData = [.. Encoding.ASCII.GetBytes(type), .. data];
        var chunk = new byte[4 + typeAndData.Length + 4];
        BinaryPrimitives.WriteInt32BigEndian(chunk, data.Length);
        typeAndData.CopyTo(chunk, 4);
        BinaryPrimitives.WriteUInt32BigEndian(chunk.AsSpan(4 + typeAndData.Length), Crc32(typeAndData));
        return chunk;
    }

    private static List<string> WebpChunks(byte[] webp)
    {
        var chunks = new List<string>();
        for (var offset = 12; offset + 8 <= webp.Length;)
        {
            chunks.Add(Encoding.ASCII.GetString(webp, offset, 4));
            var size = BinaryPrimitives.ReadInt32LittleEndian(webp.AsSpan(offset + 4));
            offset += 8 + size + (size % 2);
        }

        return chunks;
    }

    private static uint Crc32(byte[] bytes)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in bytes)
        {
            crc ^= b;
            for (var bit = 0; bit < 8; bit++)
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
        }

        return ~crc;
    }
}

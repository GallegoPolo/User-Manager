using System.Buffers.Binary;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using SkiaSharp;
using UserManager.Application.Avatars;
using UserManager.Application.Common;
using UserManager.Infrastructure.Images;

namespace UserManager.Infrastructure.IntegrationTests.Images;

public sealed class SkiaAvatarImageProcessorTests
{
    private readonly SkiaAvatarImageProcessor _processor = new(NullLogger<SkiaAvatarImageProcessor>.Instance);

    [Theory]
    [InlineData(SKEncodedImageFormat.Png)]
    [InlineData(SKEncodedImageFormat.Jpeg)]
    [InlineData(SKEncodedImageFormat.Webp)]
    public async Task ProcessAsync_SupportedFormat_ReturnsWebp(SKEncodedImageFormat format)
    {
        // Arrange
        var input = TestImages.Solid(64, 32, format);

        // Act
        var result = await ProcessAsync(input);

        // Assert
        Assert.True(result.IsSuccess);
        using var codec = SKCodec.Create(new MemoryStream(result.Value!.Content));
        Assert.Equal(SKEncodedImageFormat.Webp, codec.EncodedFormat);
        AssertOnlyImageChunks(result.Value.Content);
    }

    [Fact]
    public async Task ProcessAsync_JpegWithGpsExif_OutputHasNoExif()
    {
        // Arrange
        var input = TestImages.JpegWithExif(TestImages.Solid(64, 32, SKEncodedImageFormat.Jpeg), orientation: 1, withPrivateData: true);
        Assert.Contains(TestImages.CameraMake, Encoding.ASCII.GetString(input));

        // Act
        var result = await ProcessAsync(input);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.DoesNotContain(TestImages.CameraMake, Encoding.ASCII.GetString(result.Value!.Content));
        AssertOnlyImageChunks(result.Value.Content);
    }

    [Theory]
    [InlineData(1, 200, 100, "RGBW")]
    [InlineData(2, 200, 100, "GRWB")]
    [InlineData(3, 200, 100, "WBGR")]
    [InlineData(4, 200, 100, "BWRG")]
    [InlineData(5, 100, 200, "RBGW")]
    [InlineData(6, 100, 200, "BRWG")]
    [InlineData(7, 100, 200, "WGBR")]
    [InlineData(8, 100, 200, "GWRB")]
    public async Task ProcessAsync_JpegWithExifOrientation_OutputIsUpright(ushort orientation, int width, int height, string quadrants)
    {
        // Arrange
        var input = TestImages.JpegWithExif(TestImages.Quadrants(200, 100, SKEncodedImageFormat.Jpeg), orientation);

        // Act
        var result = await ProcessAsync(input);

        // Assert
        Assert.True(result.IsSuccess);
        using var output = SKBitmap.Decode(result.Value!.Content);
        Assert.Equal((width, height), (output.Width, output.Height));
        Assert.Equal(quadrants, Quadrants(output));
        AssertOnlyImageChunks(result.Value.Content);
    }

    [Fact]
    public async Task ProcessAsync_JpegOrientation6AndLarge_IsRotatedThenFitsIn512()
    {
        // Arrange
        var input = TestImages.JpegWithExif(TestImages.Quadrants(2000, 1000, SKEncodedImageFormat.Jpeg), orientation: 6);

        // Act
        var result = await ProcessAsync(input);

        // Assert
        Assert.True(result.IsSuccess);
        using var output = SKBitmap.Decode(result.Value!.Content);
        Assert.Equal((256, 512), (output.Width, output.Height));
        Assert.Equal("BRWG", Quadrants(output));
    }

    [Theory]
    [InlineData(5000, 10)]
    [InlineData(10, 5000)]
    [InlineData(4097, 4096)]
    public async Task ProcessAsync_DimensionAboveLimit_FailsWithDimensionsMessage(int width, int height)
    {
        // Arrange
        var input = TestImages.Solid(width, height);

        // Act
        var result = await ProcessAsync(input);

        // Assert
        AssertFileError(result, AvatarRules.DimensionsTooLarge);
    }

    [Fact]
    public async Task ProcessAsync_ExactlyAtDimensionLimit_Succeeds()
    {
        // Arrange
        var input = TestImages.Solid(4096, 4096);

        // Act
        var result = await ProcessAsync(input);

        // Assert
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task ProcessAsync_ApngWithInvalidFrameControl_UsesOnlyDefaultImage()
    {
        // Arrange
        var png = TestImages.Solid(32, 32);
        var animationControl = new byte[8];
        BinaryPrimitives.WriteInt32BigEndian(animationControl, 1);
        var frameControl = new byte[26];
        BinaryPrimitives.WriteInt32BigEndian(frameControl.AsSpan(4), 1000);
        BinaryPrimitives.WriteInt32BigEndian(frameControl.AsSpan(8), 1000);
        const int afterHeader = 8 + 4 + 4 + 13 + 4;
        byte[] input =
        [
            .. png[..afterHeader],
            .. TestImages.PngChunk("acTL", animationControl),
            .. TestImages.PngChunk("fcTL", frameControl),
            .. png[afterHeader..]
        ];

        // Act
        var result = await ProcessAsync(input);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal((32, 32), Size(result.Value!.Content));
        AssertOnlyImageChunks(result.Value.Content);
    }

    [Fact]
    public async Task ProcessAsync_AnimatedWebp_OutputHasOneFrame()
    {
        // Arrange
        var input = TestImages.AnimatedWebp();
        Assert.Contains("ANIM", WebpChunks(input));

        // Act
        var result = await ProcessAsync(input);

        // Assert
        Assert.True(result.IsSuccess);
        AssertOnlyImageChunks(result.Value!.Content);
        using var output = SKBitmap.Decode(result.Value.Content);
        Assert.Equal('R', ColorName(output.GetPixel(16, 16)));
    }

    [Fact]
    public async Task ProcessAsync_WebpWithExifAndXmp_OutputHasOnlyImageChunks()
    {
        // Arrange
        var input = TestImages.WebpWithExifAndXmp(32, 32);
        Assert.Contains("EXIF", WebpChunks(input));
        Assert.Contains("XMP ", WebpChunks(input));

        // Act
        var result = await ProcessAsync(input);

        // Assert
        Assert.True(result.IsSuccess);
        AssertOnlyImageChunks(result.Value!.Content);
    }

    [Fact]
    public async Task ProcessAsync_StreamNotAtStart_ProcessesFromCurrentPosition()
    {
        // Arrange
        byte[] prefix = [1, 2, 3];
        using var stream = new MemoryStream([.. prefix, .. TestImages.Solid(16, 16)]);
        stream.Position = prefix.Length;

        // Act
        var result = await _processor.ProcessAsync(stream, CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task ProcessAsync_DoesNotDisposeInputStream()
    {
        // Arrange
        using var stream = new MemoryStream(TestImages.Solid(16, 16));

        // Act
        await _processor.ProcessAsync(stream, CancellationToken.None);

        // Assert
        Assert.True(stream.CanRead);
    }

    [Fact]
    public async Task ProcessAsync_HeaderDeclaringHugeImage_FailsWithoutDecoding()
    {
        // Arrange
        byte[] emptyImageData = [0x78, 0x9C, 0x03, 0x00, 0x00, 0x00, 0x00, 0x01];
        var input = TestImages.PngDeclaring(50_000, 50_000, TestImages.PngChunk("IDAT", emptyImageData));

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
        var input = TestImages.Gif();

        // Act
        var result = await ProcessAsync(input);

        // Assert
        AssertFileError(result, AvatarRules.UnsupportedFormat);
    }

    [Fact]
    public async Task ProcessAsync_Bmp_FailsWithUnsupportedFormat()
    {
        // Arrange
        var input = TestImages.Bmp(8, 8);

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
        var png = TestImages.Quadrants(64, 64, SKEncodedImageFormat.Png);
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
        var input = TestImages.Solid(32, 32).Concat(script).ToArray();

        // Act
        var result = await ProcessAsync(input);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.DoesNotContain("<script>", Encoding.ASCII.GetString(result.Value!.Content));
        AssertOnlyImageChunks(result.Value.Content);
    }

    [Fact]
    public async Task ProcessAsync_LargeImage_IsResizedTo512()
    {
        // Arrange
        var input = TestImages.Solid(2000, 1000);

        // Act
        var result = await ProcessAsync(input);

        // Assert
        Assert.Equal((512, 256), Size(result.Value!.Content));
        AssertOnlyImageChunks(result.Value.Content);
    }

    [Fact]
    public async Task ProcessAsync_SmallImage_IsNotEnlarged()
    {
        // Arrange
        var input = TestImages.Solid(100, 50);

        // Act
        var result = await ProcessAsync(input);

        // Assert
        Assert.Equal((100, 50), Size(result.Value!.Content));
    }

    [Fact]
    public async Task ProcessAsync_PngWithDisplayP3Profile_IsConvertedToSrgb()
    {
        // Arrange
        var input = TestImages.DisplayP3Png(new SKColor(0, 200, 0));
        Assert.Contains("iCCP", Encoding.ASCII.GetString(input));

        // Act
        var result = await ProcessAsync(input);

        // Assert
        Assert.True(result.IsSuccess);
        using var output = SKBitmap.Decode(result.Value!.Content);
        var pixel = output.GetPixel(8, 8);
        Assert.InRange(pixel.Red, 0, 8);
        Assert.InRange(pixel.Green, 192, 208);
        Assert.InRange(pixel.Blue, 0, 8);
        AssertOnlyImageChunks(result.Value.Content);
    }

    [Fact]
    public async Task ProcessAsync_TransparentPng_KeepsTransparency()
    {
        // Arrange
        var input = TestImages.Transparent(32, 32);

        // Act
        var result = await ProcessAsync(input);

        // Assert
        Assert.True(result.IsSuccess);
        using var output = SKBitmap.Decode(result.Value!.Content);
        Assert.Equal(0, output.GetPixel(16, 16).Alpha);
        AssertOnlyImageChunks(result.Value.Content);
    }

    [Fact]
    public async Task ProcessAsync_CancelledToken_Throws()
    {
        // Arrange
        using var stream = new MemoryStream(TestImages.Solid(16, 16));

        // Act
        var processing = _processor.ProcessAsync(stream, new CancellationToken(canceled: true));

        // Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => processing);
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

    private static void AssertOnlyImageChunks(byte[] webp)
    {
        var chunks = WebpChunks(webp);
        Assert.Contains(chunks, chunk => chunk is "VP8 " or "VP8L");
        Assert.All(chunks, chunk => Assert.Contains(chunk, new[] { "VP8 ", "VP8L", "VP8X", "ALPH" }));
    }

    private static (int Width, int Height) Size(byte[] image)
    {
        using var codec = SKCodec.Create(new MemoryStream(image));
        return (codec.Info.Width, codec.Info.Height);
    }

    private static string Quadrants(SKBitmap bitmap)
    {
        var (left, right) = (bitmap.Width / 4, bitmap.Width * 3 / 4);
        var (top, bottom) = (bitmap.Height / 4, bitmap.Height * 3 / 4);
        return string.Concat(
            ColorName(bitmap.GetPixel(left, top)),
            ColorName(bitmap.GetPixel(right, top)),
            ColorName(bitmap.GetPixel(left, bottom)),
            ColorName(bitmap.GetPixel(right, bottom)));
    }

    private static char ColorName(SKColor color) => (color.Red, color.Green, color.Blue) switch
    {
        (> 200, > 200, > 200) => 'W',
        (> 150, < 100, < 100) => 'R',
        (< 100, > 150, < 100) => 'G',
        (< 100, < 100, > 150) => 'B',
        _ => '?'
    };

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
}

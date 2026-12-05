using System.Buffers.Binary;
using System.Text;
using SkiaSharp;

namespace UserManager.Infrastructure.IntegrationTests.Images;

internal static class TestImages
{
    public const string CameraMake = "CelularDeTeste";

    public static byte[] Solid(int width, int height, SKEncodedImageFormat format = SKEncodedImageFormat.Png)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(new SKColor(200, 120, 40));
        return Encode(bitmap, format);
    }

    public static byte[] Quadrants(int width, int height, SKEncodedImageFormat format)
    {
        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        {
            var (halfWidth, halfHeight) = (width / 2f, height / 2f);
            Fill(canvas, SKColors.Red, 0, 0, halfWidth, halfHeight);
            Fill(canvas, SKColors.Lime, halfWidth, 0, halfWidth, halfHeight);
            Fill(canvas, SKColors.Blue, 0, halfHeight, halfWidth, halfHeight);
            Fill(canvas, SKColors.White, halfWidth, halfHeight, halfWidth, halfHeight);
        }

        return Encode(bitmap, format);
    }

    public static byte[] Transparent(int width, int height)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(SKColors.Transparent);
        return Encode(bitmap, SKEncodedImageFormat.Png);
    }

    public static byte[] DisplayP3Png(SKColor srgbColor)
    {
        var displayP3 = SKColorSpace.CreateRgb(SKColorSpaceTransferFn.Srgb, SKColorSpaceXyz.DisplayP3);
        using var bitmap = new SKBitmap(new SKImageInfo(16, 16, SKColorType.Rgba8888, SKAlphaType.Premul, displayP3));
        using (var canvas = new SKCanvas(bitmap))
            canvas.Clear(srgbColor);
        return Encode(bitmap, SKEncodedImageFormat.Png);
    }

    public static byte[] AnimatedWebp()
    {
        using var first = new SKBitmap(32, 32);
        first.Erase(SKColors.Red);
        using var second = new SKBitmap(32, 32);
        second.Erase(SKColors.Blue);
        using var firstPixels = first.PeekPixels();
        using var secondPixels = second.PeekPixels();
        SKWebpEncoderFrame[] frames = [new(firstPixels, TimeSpan.FromMilliseconds(100)), new(secondPixels, TimeSpan.FromMilliseconds(100))];
        using var data = SKWebpEncoder.EncodeAnimated(frames, new SKWebpEncoderOptions(SKWebpEncoderCompression.Lossy, 80));
        return data!.ToArray();
    }

    public static byte[] Gif() => Convert.FromBase64String("R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7");

    public static byte[] Bmp(int width, int height)
    {
        var rowSize = (width * 3 + 3) & ~3;
        var bytes = new byte[54 + rowSize * height];
        bytes[0] = (byte)'B';
        bytes[1] = (byte)'M';
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(2), bytes.Length);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(10), 54);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(14), 40);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(18), width);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(22), height);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(26), 1);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(28), 24);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(34), rowSize * height);
        return bytes;
    }

    public static byte[] JpegWithExif(byte[] jpeg, ushort orientation, bool withPrivateData = false) =>
        [.. jpeg[..2], .. ExifApp1(orientation, withPrivateData), .. jpeg[2..]];

    public static byte[] WebpWithExifAndXmp(int width, int height)
    {
        var simple = Solid(width, height, SKEncodedImageFormat.Webp);
        var extendedHeader = new byte[10];
        extendedHeader[0] = 0x08 | 0x04;
        WriteUInt24(extendedHeader.AsSpan(4), width - 1);
        WriteUInt24(extendedHeader.AsSpan(7), height - 1);
        byte[] body =
        [
            .. "WEBP"u8,
            .. RiffChunk("VP8X", extendedHeader),
            .. simple[12..],
            .. RiffChunk("EXIF", ExifTiff(orientation: 1, withPrivateData: true)),
            .. RiffChunk("XMP ", "<x:xmpmeta xmlns:x=\"adobe:ns:meta/\">segredo</x:xmpmeta>"u8.ToArray())
        ];
        return [.. "RIFF"u8, .. BitConverter.GetBytes(body.Length), .. body];
    }

    public static byte[] PngDeclaring(int width, int height, params byte[][] chunksAfterHeader)
    {
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(0), width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        header[8] = 8;
        header[9] = 6;

        return
        [
            0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
            .. PngChunk("IHDR", header),
            .. chunksAfterHeader.SelectMany(chunk => chunk),
            .. PngChunk("IEND", [])
        ];
    }

    public static byte[] PngChunk(string type, byte[] data)
    {
        byte[] typeAndData = [.. Encoding.ASCII.GetBytes(type), .. data];
        var chunk = new byte[4 + typeAndData.Length + 4];
        BinaryPrimitives.WriteInt32BigEndian(chunk, data.Length);
        typeAndData.CopyTo(chunk, 4);
        BinaryPrimitives.WriteUInt32BigEndian(chunk.AsSpan(4 + typeAndData.Length), Crc32(typeAndData));
        return chunk;
    }

    private static byte[] Encode(SKBitmap bitmap, SKEncodedImageFormat format)
    {
        using var pixmap = bitmap.PeekPixels();
        using var data = pixmap.Encode(format, 100);
        return data!.ToArray();
    }

    private static void Fill(SKCanvas canvas, SKColor color, float x, float y, float width, float height)
    {
        using var paint = new SKPaint { Color = color };
        canvas.DrawRect(SKRect.Create(x, y, width, height), paint);
    }

    private static byte[] ExifApp1(ushort orientation, bool withPrivateData)
    {
        byte[] payload = [.. "Exif\0\0"u8, .. ExifTiff(orientation, withPrivateData)];
        var segment = new byte[4 + payload.Length];
        segment[0] = 0xFF;
        segment[1] = 0xE1;
        BinaryPrimitives.WriteUInt16BigEndian(segment.AsSpan(2), (ushort)(payload.Length + 2));
        payload.CopyTo(segment, 4);
        return segment;
    }

    private static byte[] ExifTiff(ushort orientation, bool withPrivateData)
    {
        var tiff = new List<byte>();
        void U16(int value) { tiff.Add((byte)value); tiff.Add((byte)(value >> 8)); }
        void U32(int value) { U16(value & 0xFFFF); U16(value >> 16); }

        tiff.AddRange("II"u8.ToArray());
        U16(42);
        U32(8);
        var entries = withPrivateData ? 3 : 1;
        var directoryEnd = 8 + 2 + entries * 12 + 4;
        var make = Encoding.ASCII.GetBytes(CameraMake + "\0");

        U16(entries);
        U16(0x0112); U16(3); U32(1); U16(orientation); U16(0);
        if (withPrivateData)
        {
            U16(0x010F); U16(2); U32(make.Length); U32(directoryEnd);
            U16(0x8825); U16(4); U32(1); U32(directoryEnd + make.Length);
        }

        U32(0);
        if (withPrivateData)
        {
            tiff.AddRange(make);
            U16(1);
            U16(0x0001); U16(2); U32(2); tiff.AddRange("S\0\0\0"u8.ToArray());
            U32(0);
        }

        return [.. tiff];
    }

    private static byte[] RiffChunk(string fourCc, byte[] data)
    {
        var chunk = new byte[8 + data.Length + data.Length % 2];
        Encoding.ASCII.GetBytes(fourCc).CopyTo(chunk, 0);
        BinaryPrimitives.WriteInt32LittleEndian(chunk.AsSpan(4), data.Length);
        data.CopyTo(chunk, 8);
        return chunk;
    }

    private static void WriteUInt24(Span<byte> target, int value)
    {
        target[0] = (byte)value;
        target[1] = (byte)(value >> 8);
        target[2] = (byte)(value >> 16);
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

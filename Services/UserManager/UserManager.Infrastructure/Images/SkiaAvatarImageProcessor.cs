using Microsoft.Extensions.Logging;
using SkiaSharp;
using UserManager.Application.Avatars;
using UserManager.Application.Common;

namespace UserManager.Infrastructure.Images;

public sealed class SkiaAvatarImageProcessor : IAvatarImageProcessor
{
    private const int MaxConcurrentProcessing = 2;
    private const int WebpQuality = 80;

    private readonly SemaphoreSlim _slots = new(MaxConcurrentProcessing, MaxConcurrentProcessing);
    private readonly ILogger<SkiaAvatarImageProcessor> _logger;

    public SkiaAvatarImageProcessor(ILogger<SkiaAvatarImageProcessor> logger)
    {
        _logger = logger;
    }

    public async Task<Result<ProcessedAvatar>> ProcessAsync(Stream input, CancellationToken cancellationToken)
    {
        await _slots.WaitAsync(cancellationToken);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Process(input);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogWarning(exception, "Avatar image rejected after an unexpected decoder failure");
            return Failure(AvatarRules.UnsupportedFormat);
        }
        finally
        {
            _slots.Release();
        }
    }

    private static Result<ProcessedAvatar> Process(Stream input)
    {
        using var skStream = new SKManagedStream(input, disposeManagedStream: false);
        using var codec = SKCodec.Create(skStream);
        if (codec is null || !IsAccepted(codec.EncodedFormat))
            return Failure(AvatarRules.UnsupportedFormat);

        var (width, height) = (codec.Info.Width, codec.Info.Height);
        if (width > AvatarRules.MaxInputDimension || height > AvatarRules.MaxInputDimension)
            return Failure(AvatarRules.DimensionsTooLarge);

        using var decoded = new SKBitmap(SrgbInfo(width, height));
        if (codec.GetPixels(decoded.Info, decoded.GetPixels()) != SKCodecResult.Success)
            return Failure(AvatarRules.UnsupportedFormat);

        using var upright = ResizeAndOrient(decoded, codec.EncodedOrigin);
        return Result<ProcessedAvatar>.Success(new ProcessedAvatar(EncodeWebp(upright)));
    }

    private static bool IsAccepted(SKEncodedImageFormat format) =>
        format is SKEncodedImageFormat.Png or SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Webp;

    private static SKBitmap ResizeAndOrient(SKBitmap decoded, SKEncodedOrigin origin)
    {
        var swaps = EncodedOriginTransform.SwapsDimensions(origin);
        var (uprightWidth, uprightHeight) = swaps ? (decoded.Height, decoded.Width) : (decoded.Width, decoded.Height);
        var scale = Math.Min(1f, (float)AvatarRules.MaxOutputDimension / Math.Max(uprightWidth, uprightHeight));
        var targetWidth = Math.Max(1, (int)Math.Round(uprightWidth * scale));
        var targetHeight = Math.Max(1, (int)Math.Round(uprightHeight * scale));
        var (storedWidth, storedHeight) = swaps ? (targetHeight, targetWidth) : (targetWidth, targetHeight);

        using var resized = scale < 1f ? Resize(decoded, storedWidth, storedHeight) : null;
        var source = resized ?? decoded;

        var untagged = new SKBitmap(new SKImageInfo(targetWidth, targetHeight, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(untagged);
        canvas.Clear(SKColors.Transparent);
        canvas.SetMatrix(EncodedOriginTransform.ToMatrix(origin, source.Width, source.Height));
        canvas.DrawBitmap(source, 0, 0, new SKSamplingOptions(SKFilterMode.Nearest));
        return untagged;
    }

    private static SKBitmap Resize(SKBitmap source, int width, int height) =>
        source.Resize(SrgbInfo(width, height), new SKSamplingOptions(SKCubicResampler.Mitchell))
            ?? throw new InvalidOperationException("Image resizing failed.");

    private static byte[] EncodeWebp(SKBitmap bitmap)
    {
        using var pixmap = bitmap.PeekPixels();
        using var webp = SKWebpEncoder.Encode(pixmap, new SKWebpEncoderOptions(SKWebpEncoderCompression.Lossy, WebpQuality))
            ?? throw new InvalidOperationException("WebP encoding failed.");
        return webp.ToArray();
    }

    private static SKImageInfo SrgbInfo(int width, int height) =>
        new(width, height, SKColorType.Rgba8888, SKAlphaType.Premul, SKColorSpace.CreateSrgb());

    private static Result<ProcessedAvatar> Failure(string message) =>
        Result<ProcessedAvatar>.Failure(AvatarRules.FileField, message);
}

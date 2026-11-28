using Microsoft.Extensions.Logging;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Metadata;
using SixLabors.ImageSharp.Processing;
using UserManager.Application.Avatars;
using UserManager.Application.Common;

namespace UserManager.Infrastructure.Images;

public sealed class ImageSharpAvatarImageProcessor : IAvatarImageProcessor
{
    private static readonly DecoderOptions Decoder = new()
    {
        Configuration = new Configuration(new PngConfigurationModule(), new JpegConfigurationModule(), new WebpConfigurationModule()),
        MaxFrames = 1,
        ColorProfileHandling = ColorProfileHandling.Convert
    };

    private static readonly WebpEncoder Encoder = new() { FileFormat = WebpFileFormatType.Lossy, Quality = 80, SkipMetadata = true };

    private const int MaxConcurrentProcessing = 2;

    private readonly SemaphoreSlim _slots = new(MaxConcurrentProcessing, MaxConcurrentProcessing);
    private readonly ILogger<ImageSharpAvatarImageProcessor> _logger;

    public ImageSharpAvatarImageProcessor(ILogger<ImageSharpAvatarImageProcessor> logger)
    {
        _logger = logger;
    }

    public async Task<Result<ProcessedAvatar>> ProcessAsync(Stream input, CancellationToken cancellationToken)
    {
        await _slots.WaitAsync(cancellationToken);
        try
        {
            return await ProcessExclusivelyAsync(input, cancellationToken);
        }
        catch (ImageFormatException)
        {
            return Failure(AvatarRules.UnsupportedFormat);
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

    private static async Task<Result<ProcessedAvatar>> ProcessExclusivelyAsync(Stream input, CancellationToken cancellationToken)
    {
        var start = input.Position;
        var info = await Image.IdentifyAsync(Decoder, input, cancellationToken);
        if (info.Width > AvatarRules.MaxInputDimension || info.Height > AvatarRules.MaxInputDimension)
            return Failure(AvatarRules.DimensionsTooLarge);

        input.Position = start;
        using var image = await Image.LoadAsync(Decoder, input, cancellationToken);

        image.Mutate(context => context.AutoOrient());
        if (image.Width > AvatarRules.MaxOutputDimension || image.Height > AvatarRules.MaxOutputDimension)
            image.Mutate(context => context.Resize(new ResizeOptions
            {
                Mode = ResizeMode.Max,
                Size = new Size(AvatarRules.MaxOutputDimension, AvatarRules.MaxOutputDimension)
            }));
        StripMetadata(image);

        using var output = new MemoryStream();
        await image.SaveAsync(output, Encoder, cancellationToken);
        return Result<ProcessedAvatar>.Success(new ProcessedAvatar(output.ToArray()));
    }

    private static void StripMetadata(Image image)
    {
        Strip(image.Metadata);
        foreach (var frame in image.Frames)
            Strip(frame.Metadata);
    }

    private static void Strip(ImageMetadata metadata)
    {
        metadata.ExifProfile = null;
        metadata.IccProfile = null;
        metadata.XmpProfile = null;
        metadata.IptcProfile = null;
        metadata.CicpProfile = null;
    }

    private static void Strip(ImageFrameMetadata metadata)
    {
        metadata.ExifProfile = null;
        metadata.IccProfile = null;
        metadata.XmpProfile = null;
        metadata.IptcProfile = null;
        metadata.CicpProfile = null;
    }

    private static Result<ProcessedAvatar> Failure(string message) =>
        Result<ProcessedAvatar>.Failure(AvatarRules.FileField, message);
}

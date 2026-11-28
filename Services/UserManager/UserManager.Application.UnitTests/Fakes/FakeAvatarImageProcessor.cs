using UserManager.Application.Avatars;
using UserManager.Application.Common;

namespace UserManager.Application.UnitTests.Fakes;

public sealed class FakeAvatarImageProcessor : IAvatarImageProcessor
{
    public static readonly byte[] Output = [0x52, 0x49, 0x46, 0x46];

    public string? Rejection { get; set; }

    public byte[]? ReceivedInput { get; private set; }

    public async Task<Result<ProcessedAvatar>> ProcessAsync(Stream input, CancellationToken cancellationToken)
    {
        using var copy = new MemoryStream();
        await input.CopyToAsync(copy, cancellationToken);
        ReceivedInput = copy.ToArray();

        return Rejection is null
            ? Result<ProcessedAvatar>.Success(new ProcessedAvatar(Output))
            : Result<ProcessedAvatar>.Failure(AvatarRules.FileField, Rejection);
    }
}

using UserManager.Application.Common;

namespace UserManager.Application.Avatars;

public interface IAvatarImageProcessor
{
    Task<Result<ProcessedAvatar>> ProcessAsync(Stream input, CancellationToken cancellationToken);
}

public sealed record ProcessedAvatar(byte[] Content);

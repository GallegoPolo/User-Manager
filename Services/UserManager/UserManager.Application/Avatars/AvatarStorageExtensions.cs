using Microsoft.Extensions.Logging;

namespace UserManager.Application.Avatars;

public static class AvatarStorageExtensions
{
    public static async Task TryDeleteAsync(this IAvatarStorage storage, Guid userId, Guid avatarId, ILogger logger)
    {
        try
        {
            await storage.DeleteAsync(userId, avatarId, CancellationToken.None);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Could not delete avatar {AvatarId} of user {UserId}; the blob is now orphaned", avatarId, userId);
        }
    }
}

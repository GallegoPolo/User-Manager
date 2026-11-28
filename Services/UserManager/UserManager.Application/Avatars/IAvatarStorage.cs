namespace UserManager.Application.Avatars;

public interface IAvatarStorage
{
    Task SaveAsync(Guid userId, Guid avatarId, ReadOnlyMemory<byte> content, CancellationToken cancellationToken);

    Task<Stream?> OpenReadAsync(Guid userId, Guid avatarId, CancellationToken cancellationToken);

    Task DeleteAsync(Guid userId, Guid avatarId, CancellationToken cancellationToken);
}

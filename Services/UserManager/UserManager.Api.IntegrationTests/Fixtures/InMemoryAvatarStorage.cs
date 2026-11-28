using System.Collections.Concurrent;
using UserManager.Application.Avatars;

namespace UserManager.Api.IntegrationTests.Fixtures;

public sealed class InMemoryAvatarStorage : IAvatarStorage
{
    private readonly ConcurrentDictionary<(Guid UserId, Guid AvatarId), byte[]> _blobs = new();

    public bool IsDown { get; set; }

    public bool Contains(Guid userId, Guid avatarId) => _blobs.ContainsKey((userId, avatarId));

    public Task SaveAsync(Guid userId, Guid avatarId, ReadOnlyMemory<byte> content, CancellationToken cancellationToken)
    {
        ThrowIfDown();
        _blobs[(userId, avatarId)] = content.ToArray();
        return Task.CompletedTask;
    }

    public Task<Stream?> OpenReadAsync(Guid userId, Guid avatarId, CancellationToken cancellationToken)
    {
        ThrowIfDown();
        return Task.FromResult<Stream?>(_blobs.TryGetValue((userId, avatarId), out var content) ? new MemoryStream(content) : null);
    }

    public Task DeleteAsync(Guid userId, Guid avatarId, CancellationToken cancellationToken)
    {
        ThrowIfDown();
        _blobs.TryRemove((userId, avatarId), out _);
        return Task.CompletedTask;
    }

    private void ThrowIfDown()
    {
        if (IsDown)
            throw new IOException("avatar storage unavailable");
    }
}

using UserManager.Application.Avatars;

namespace UserManager.Application.UnitTests.Fakes;

public sealed class FakeAvatarStorage : IAvatarStorage
{
    private readonly Dictionary<(Guid UserId, Guid AvatarId), byte[]> _blobs = [];
    private readonly List<string> _log;

    public FakeAvatarStorage(List<string>? log = null)
    {
        _log = log ?? [];
    }

    public bool FailOnDelete { get; set; }

    public bool FailOnSave { get; set; }

    public Action? OnSave { get; set; }

    public IReadOnlyList<string> Log => _log;

    public bool Contains(Guid userId, Guid avatarId) => _blobs.ContainsKey((userId, avatarId));

    public FakeAvatarStorage With(Guid userId, Guid avatarId, byte[] content)
    {
        _blobs[(userId, avatarId)] = content;
        return this;
    }

    public Task SaveAsync(Guid userId, Guid avatarId, ReadOnlyMemory<byte> content, CancellationToken cancellationToken)
    {
        _log.Add($"save-blob {avatarId}");
        OnSave?.Invoke();
        if (FailOnSave)
            throw new IOException("storage unavailable");

        _blobs[(userId, avatarId)] = content.ToArray();
        return Task.CompletedTask;
    }

    public Task<Stream?> OpenReadAsync(Guid userId, Guid avatarId, CancellationToken cancellationToken) =>
        Task.FromResult<Stream?>(_blobs.TryGetValue((userId, avatarId), out var content) ? new MemoryStream(content) : null);

    public Task DeleteAsync(Guid userId, Guid avatarId, CancellationToken cancellationToken)
    {
        _log.Add($"delete-blob {avatarId}");
        if (FailOnDelete)
            throw new IOException("storage unavailable");

        _blobs.Remove((userId, avatarId));
        return Task.CompletedTask;
    }
}

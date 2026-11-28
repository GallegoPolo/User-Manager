using Microsoft.Extensions.Logging.Abstractions;
using UserManager.Application.Avatars;
using UserManager.Application.Common;
using UserManager.Application.UnitTests.Fakes;
using UserManager.Application.UseCases.Avatars.Commands;
using UserManager.Application.UseCases.Avatars.Handlers;
using UserManager.Application.UseCases.Avatars.Queries;
using UserManager.Application.UseCases.Users.Commands;
using UserManager.Application.UseCases.Users.Handlers;
using UserManager.Domain.Entities;
using UserManager.Domain.ValueObjects;

namespace UserManager.Application.UnitTests.UseCases.Avatars;

public sealed class AvatarHandlersTests
{
    private static readonly byte[] Upload = [1, 2, 3];

    private readonly User _ana = User.Provision("kc-ana", "Ana", Email.Create("ana@example.com"));
    private readonly FakeUserRepository _users = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly List<string> _log = [];
    private readonly FakeAvatarStorage _storage;
    private readonly FakeAvatarImageProcessor _processor = new();

    public AvatarHandlersTests()
    {
        _users.With(_ana);
        _storage = new FakeAvatarStorage(_log);
        _unitOfWork.OnSave = () => _log.Add("save-user");
    }

    [Fact]
    public async Task Change_ValidImage_StoresProcessedImageBeforeSavingUser()
    {
        // Act
        var result = await ChangeAsync();

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(result.Value, _ana.AvatarId);
        Assert.Equal(Upload, _processor.ReceivedInput);
        Assert.Equal([$"save-blob {result.Value}", "save-user"], _log);
        await using var stored = await _storage.OpenReadAsync(_ana.Id, result.Value, CancellationToken.None);
        Assert.Equal(FakeAvatarImageProcessor.Output, ReadAll(stored!));
    }

    [Fact]
    public async Task Change_WithPreviousAvatar_DeletesPreviousBlobAfterSave()
    {
        // Arrange
        var previous = Guid.NewGuid();
        _ana.ChangeAvatar(previous);
        _storage.With(_ana.Id, previous, [9]);

        // Act
        var result = await ChangeAsync();

        // Assert
        Assert.Equal([$"save-blob {result.Value}", "save-user", $"delete-blob {previous}"], _log);
        Assert.False(_storage.Contains(_ana.Id, previous));
    }

    [Fact]
    public async Task Change_SaveFails_DeletesNewBlobAndRethrows()
    {
        // Arrange
        _unitOfWork.OnSave = () => throw new InvalidOperationException("database down");

        // Act
        var change = () => ChangeAsync();

        // Assert
        await Assert.ThrowsAsync<InvalidOperationException>(change);
        var saved = Guid.Parse(_log[0]["save-blob ".Length..]);
        Assert.Equal($"delete-blob {saved}", _log[1]);
        Assert.False(_storage.Contains(_ana.Id, saved));
    }

    [Fact]
    public async Task Change_SaveFailsWithPreviousAvatar_KeepsPreviousBlob()
    {
        // Arrange
        var previous = Guid.NewGuid();
        _ana.ChangeAvatar(previous);
        _storage.With(_ana.Id, previous, [9]);
        _unitOfWork.OnSave = () => throw new InvalidOperationException("database down");

        // Act
        var change = () => ChangeAsync();

        // Assert
        await Assert.ThrowsAsync<InvalidOperationException>(change);
        Assert.True(_storage.Contains(_ana.Id, previous));
    }

    [Fact]
    public async Task Change_BlobSaveFails_TriesToDeletePartialBlobAndRethrows()
    {
        // Arrange
        _storage.FailOnSave = true;

        // Act
        var change = () => ChangeAsync();

        // Assert
        await Assert.ThrowsAsync<IOException>(change);
        var saved = _log[0]["save-blob ".Length..];
        Assert.Equal($"delete-blob {saved}", Assert.Single(_log, entry => entry.StartsWith("delete-blob")));
        Assert.Null(_ana.AvatarId);
    }

    [Fact]
    public async Task Change_RequestCancelledAfterBlobSaved_StillCommits()
    {
        // Arrange
        using var request = new CancellationTokenSource();
        _storage.OnSave = request.Cancel;

        // Act
        var result = await ChangeAsync(request.Token);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(1, _unitOfWork.SaveCount);
        Assert.True(_storage.Contains(_ana.Id, result.Value));
    }

    [Fact]
    public async Task Change_DeletingPreviousFails_StillSucceeds()
    {
        // Arrange
        _ana.ChangeAvatar(Guid.NewGuid());
        _storage.FailOnDelete = true;

        // Act
        var result = await ChangeAsync();

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(result.Value, _ana.AvatarId);
    }

    [Fact]
    public async Task Change_InvalidImage_ReturnsProcessorErrorAndStoresNothing()
    {
        // Arrange
        _processor.Rejection = AvatarRules.UnsupportedFormat;

        // Act
        var result = await ChangeAsync();

        // Assert
        Assert.Equal(ErrorType.Validation, result.ErrorType);
        var error = Assert.Single(result.Errors);
        Assert.Equal((AvatarRules.FileField, AvatarRules.UnsupportedFormat), (error.Property, error.Message));
        Assert.Empty(_log);
        Assert.Null(_ana.AvatarId);
    }

    [Fact]
    public async Task Remove_WithoutAvatar_SucceedsWithoutStorageCall()
    {
        // Act
        var result = await new RemoveCurrentUserAvatarHandler(CurrentUser(), _users, _unitOfWork, _storage, NullLogger<RemoveCurrentUserAvatarHandler>.Instance)
            .Handle(new RemoveCurrentUserAvatarCommand(), CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Empty(_log);
    }

    [Fact]
    public async Task Remove_WithAvatar_ClearsThenDeletesBlob()
    {
        // Arrange
        var avatarId = Guid.NewGuid();
        _ana.ChangeAvatar(avatarId);
        _storage.With(_ana.Id, avatarId, [9]);

        // Act
        var result = await new RemoveCurrentUserAvatarHandler(CurrentUser(), _users, _unitOfWork, _storage, NullLogger<RemoveCurrentUserAvatarHandler>.Instance)
            .Handle(new RemoveCurrentUserAvatarCommand(), CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Null(_ana.AvatarId);
        Assert.Equal(["save-user", $"delete-blob {avatarId}"], _log);
    }

    [Fact]
    public async Task Remove_SaveFails_KeepsBlob()
    {
        // Arrange
        var avatarId = Guid.NewGuid();
        _ana.ChangeAvatar(avatarId);
        _storage.With(_ana.Id, avatarId, [9]);
        _unitOfWork.OnSave = () => throw new InvalidOperationException("database down");

        // Act
        var remove = () => new RemoveCurrentUserAvatarHandler(CurrentUser(), _users, _unitOfWork, _storage, NullLogger<RemoveCurrentUserAvatarHandler>.Instance)
            .Handle(new RemoveCurrentUserAvatarCommand(), CancellationToken.None);

        // Assert
        await Assert.ThrowsAsync<InvalidOperationException>(remove);
        Assert.True(_storage.Contains(_ana.Id, avatarId));
    }

    [Fact]
    public async Task Get_WithoutAvatar_ReturnsNotFound()
    {
        // Act
        var result = await new GetCurrentUserAvatarHandler(CurrentUser(), _users, _storage)
            .Handle(new GetCurrentUserAvatarQuery(null), CancellationToken.None);

        // Assert
        Assert.Equal(ErrorType.NotFound, result.ErrorType);
    }

    [Fact]
    public async Task Get_BlobMissing_ReturnsNotFound()
    {
        // Arrange
        _ana.ChangeAvatar(Guid.NewGuid());

        // Act
        var result = await new GetCurrentUserAvatarHandler(CurrentUser(), _users, _storage)
            .Handle(new GetCurrentUserAvatarQuery(null), CancellationToken.None);

        // Assert
        Assert.Equal(ErrorType.NotFound, result.ErrorType);
    }

    [Fact]
    public async Task Get_WithAvatar_ReturnsStoredContent()
    {
        // Arrange
        var avatarId = Guid.NewGuid();
        _ana.ChangeAvatar(avatarId);
        _storage.With(_ana.Id, avatarId, [4, 5]);

        // Act
        var result = await new GetCurrentUserAvatarHandler(CurrentUser(), _users, _storage)
            .Handle(new GetCurrentUserAvatarQuery(null), CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        await using var content = result.Value!.Content;
        Assert.Equal(new byte[] { 4, 5 }, ReadAll(content));
        Assert.False(result.Value.IsRequestedVersion);
    }

    [Fact]
    public async Task Get_WithCurrentVersion_MarksRequestedVersion()
    {
        // Arrange
        var avatarId = Guid.NewGuid();
        _ana.ChangeAvatar(avatarId);
        _storage.With(_ana.Id, avatarId, [4]);

        // Act
        var result = await new GetCurrentUserAvatarHandler(CurrentUser(), _users, _storage)
            .Handle(new GetCurrentUserAvatarQuery(avatarId), CancellationToken.None);

        // Assert
        Assert.True(result.Value!.IsRequestedVersion);
    }

    [Fact]
    public async Task Get_WithOldVersion_ReturnsCurrentWithoutMark()
    {
        // Arrange
        var avatarId = Guid.NewGuid();
        _ana.ChangeAvatar(avatarId);
        _storage.With(_ana.Id, avatarId, [4]);

        // Act
        var result = await new GetCurrentUserAvatarHandler(CurrentUser(), _users, _storage)
            .Handle(new GetCurrentUserAvatarQuery(Guid.NewGuid()), CancellationToken.None);

        // Assert
        Assert.False(result.Value!.IsRequestedVersion);
    }

    [Fact]
    public async Task DeleteUser_WithAvatar_DeletesBlobAfterCommit()
    {
        // Arrange
        var avatarId = Guid.NewGuid();
        _ana.ChangeAvatar(avatarId);
        _storage.With(_ana.Id, avatarId, [9]);

        // Act
        var result = await DeleteUserAsync();

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(["save-user", $"delete-blob {avatarId}"], _log);
    }

    [Fact]
    public async Task DeleteUser_WithoutAvatar_DoesNotTouchStorage()
    {
        // Act
        await DeleteUserAsync();

        // Assert
        Assert.Equal(["save-user"], _log);
    }

    [Fact]
    public async Task DeleteUser_CommitFails_KeepsBlob()
    {
        // Arrange
        var avatarId = Guid.NewGuid();
        _ana.ChangeAvatar(avatarId);
        _storage.With(_ana.Id, avatarId, [9]);
        _unitOfWork.OnSave = () => throw new InvalidOperationException("database down");

        // Act
        var delete = () => DeleteUserAsync();

        // Assert
        await Assert.ThrowsAsync<InvalidOperationException>(delete);
        Assert.True(_storage.Contains(_ana.Id, avatarId));
    }

    [Fact]
    public async Task DeleteUser_DeletingBlobFails_StillSucceeds()
    {
        // Arrange
        _ana.ChangeAvatar(Guid.NewGuid());
        _storage.FailOnDelete = true;

        // Act
        var result = await DeleteUserAsync();

        // Assert
        Assert.True(result.IsSuccess);
    }

    private Task<Result<Guid>> ChangeAsync(CancellationToken cancellationToken = default) =>
        new ChangeCurrentUserAvatarHandler(CurrentUser(), _users, _unitOfWork, _processor, _storage, NullLogger<ChangeCurrentUserAvatarHandler>.Instance)
            .Handle(new ChangeCurrentUserAvatarCommand(new MemoryStream(Upload), Upload.Length), cancellationToken);

    private Task<Result<bool>> DeleteUserAsync() =>
        new DeleteUserHandler(_users, _unitOfWork, _storage, NullLogger<DeleteUserHandler>.Instance)
            .Handle(new DeleteUserCommand(_ana.Id), CancellationToken.None);

    private FakeCurrentUser CurrentUser() => new FakeCurrentUser().ProvisionedAs(_ana.Id);

    private static byte[] ReadAll(Stream stream)
    {
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }
}

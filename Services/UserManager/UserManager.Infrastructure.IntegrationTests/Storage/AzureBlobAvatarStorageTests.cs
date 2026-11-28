using UserManager.Application.Avatars;
using UserManager.Infrastructure.IntegrationTests.Fixtures;
using UserManager.Infrastructure.Storage;

namespace UserManager.Infrastructure.IntegrationTests.Storage;

public sealed class AzureBlobAvatarStorageTests : IClassFixture<AzuriteFixture>
{
    private readonly AzuriteFixture _azurite;

    public AzureBlobAvatarStorageTests(AzuriteFixture azurite)
    {
        _azurite = azurite;
    }

    [Fact]
    public async Task SaveAsync_ThenOpenRead_ReturnsSameBytes()
    {
        // Arrange
        var storage = new AzureBlobAvatarStorage(_azurite.CreateServiceClient());
        var (userId, avatarId) = (Guid.NewGuid(), Guid.NewGuid());
        byte[] content = [1, 2, 3, 4, 5];

        // Act
        await storage.SaveAsync(userId, avatarId, content, CancellationToken.None);
        await using var stream = await storage.OpenReadAsync(userId, avatarId, CancellationToken.None);

        // Assert
        Assert.NotNull(stream);
        Assert.Equal(content, await ReadAllAsync(stream));
    }

    [Fact]
    public async Task SaveAsync_StoresUnderUserAndAvatarKeyWithWebpContentType()
    {
        // Arrange
        var client = _azurite.CreateServiceClient();
        var storage = new AzureBlobAvatarStorage(client);
        var (userId, avatarId) = (Guid.NewGuid(), Guid.NewGuid());

        // Act
        await storage.SaveAsync(userId, avatarId, new byte[] { 9 }, CancellationToken.None);

        // Assert
        var blob = client.GetBlobContainerClient("avatars").GetBlobClient($"{userId}/{avatarId}.webp");
        var properties = await blob.GetPropertiesAsync();
        Assert.Equal(AvatarFormat.ContentType, properties.Value.ContentType);
    }

    [Fact]
    public async Task SaveAsync_SameKeyTwice_DoesNotReplaceTheFirstBlob()
    {
        // Arrange
        var storage = new AzureBlobAvatarStorage(_azurite.CreateServiceClient());
        var (userId, avatarId) = (Guid.NewGuid(), Guid.NewGuid());
        await storage.SaveAsync(userId, avatarId, new byte[] { 1 }, CancellationToken.None);

        // Act
        var secondSave = await Record.ExceptionAsync(() =>
            storage.SaveAsync(userId, avatarId, new byte[] { 2 }, CancellationToken.None));

        // Assert
        Assert.NotNull(secondSave);
        await using var stream = await storage.OpenReadAsync(userId, avatarId, CancellationToken.None);
        Assert.Equal(new byte[] { 1 }, await ReadAllAsync(stream!));
    }

    [Fact]
    public async Task OpenReadAsync_MissingAvatar_ReturnsNull()
    {
        // Arrange
        var storage = new AzureBlobAvatarStorage(_azurite.CreateServiceClient());

        // Act
        var stream = await storage.OpenReadAsync(Guid.NewGuid(), Guid.NewGuid(), CancellationToken.None);

        // Assert
        Assert.Null(stream);
    }

    [Fact]
    public async Task DeleteAsync_MissingAvatar_DoesNotThrow()
    {
        // Arrange
        var storage = new AzureBlobAvatarStorage(_azurite.CreateServiceClient());

        // Act
        var exception = await Record.ExceptionAsync(() =>
            storage.DeleteAsync(Guid.NewGuid(), Guid.NewGuid(), CancellationToken.None));

        // Assert
        Assert.Null(exception);
    }

    [Fact]
    public async Task DeleteAsync_ExistingAvatar_RemovesIt()
    {
        // Arrange
        var storage = new AzureBlobAvatarStorage(_azurite.CreateServiceClient());
        var (userId, avatarId) = (Guid.NewGuid(), Guid.NewGuid());
        await storage.SaveAsync(userId, avatarId, new byte[] { 7 }, CancellationToken.None);

        // Act
        await storage.DeleteAsync(userId, avatarId, CancellationToken.None);

        // Assert
        Assert.Null(await storage.OpenReadAsync(userId, avatarId, CancellationToken.None));
    }

    private static async Task<byte[]> ReadAllAsync(Stream stream)
    {
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer);
        return buffer.ToArray();
    }
}

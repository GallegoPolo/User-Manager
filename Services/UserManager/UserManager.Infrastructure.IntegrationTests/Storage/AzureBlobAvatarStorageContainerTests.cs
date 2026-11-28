using UserManager.Infrastructure.IntegrationTests.Fixtures;
using UserManager.Infrastructure.Storage;

namespace UserManager.Infrastructure.IntegrationTests.Storage;

public sealed class AzureBlobAvatarStorageContainerTests : IAsyncLifetime
{
    private readonly AzuriteFixture _azurite = new();

    public Task InitializeAsync() => _azurite.InitializeAsync();

    public Task DisposeAsync() => _azurite.DisposeAsync();

    [Fact]
    public async Task ReadAndDelete_WithoutContainer_DoNotCreateIt()
    {
        // Arrange
        var client = _azurite.CreateServiceClient();
        var storage = new AzureBlobAvatarStorage(client);

        // Act
        var stream = await storage.OpenReadAsync(Guid.NewGuid(), Guid.NewGuid(), CancellationToken.None);
        await storage.DeleteAsync(Guid.NewGuid(), Guid.NewGuid(), CancellationToken.None);

        // Assert
        Assert.Null(stream);
        Assert.False(await client.GetBlobContainerClient(AzureBlobAvatarStorage.ContainerName).ExistsAsync());
    }

    [Fact]
    public async Task SaveAsync_WithoutContainer_CreatesIt()
    {
        // Arrange
        var client = _azurite.CreateServiceClient();
        var storage = new AzureBlobAvatarStorage(client);

        // Act
        await storage.SaveAsync(Guid.NewGuid(), Guid.NewGuid(), new byte[] { 1 }, CancellationToken.None);

        // Assert
        Assert.True(await client.GetBlobContainerClient(AzureBlobAvatarStorage.ContainerName).ExistsAsync());
    }
}

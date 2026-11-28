using Azure.Storage.Blobs;
using Testcontainers.Azurite;

namespace UserManager.Infrastructure.IntegrationTests.Fixtures;

public sealed class AzuriteFixture : IAsyncLifetime
{
    public const string Image = "mcr.microsoft.com/azure-storage/azurite:3.38.0";

    private readonly AzuriteContainer _container = new AzuriteBuilder(Image).Build();

    public Task InitializeAsync() => _container.StartAsync();

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    public BlobServiceClient CreateServiceClient() => new(_container.GetConnectionString());
}

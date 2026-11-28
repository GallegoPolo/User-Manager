using Azure.Storage.Blobs;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using UserManager.Application.Avatars;
using UserManager.Infrastructure.Images;

namespace UserManager.Infrastructure.Storage;

public static class StorageExtensions
{
    public static IServiceCollection AddAvatars(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("AvatarStorage")
            ?? throw new InvalidOperationException("ConnectionStrings:AvatarStorage is not configured.");

        var options = new BlobClientOptions();
        options.Retry.MaxRetries = 2;
        options.Retry.NetworkTimeout = TimeSpan.FromSeconds(10);

        services.AddSingleton(new BlobServiceClient(connectionString, options));
        services.AddSingleton<IAvatarStorage, AzureBlobAvatarStorage>();
        services.AddSingleton<IAvatarImageProcessor, ImageSharpAvatarImageProcessor>();
        return services;
    }
}

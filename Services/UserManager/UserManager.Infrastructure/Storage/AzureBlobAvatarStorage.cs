using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using UserManager.Application.Avatars;

namespace UserManager.Infrastructure.Storage;

public sealed class AzureBlobAvatarStorage : IAvatarStorage
{
    public const string ContainerName = "avatars";

    private readonly BlobContainerClient _container;
    private readonly SemaphoreSlim _creationLock = new(1, 1);
    private volatile bool _containerReady;

    public AzureBlobAvatarStorage(BlobServiceClient serviceClient)
    {
        _container = serviceClient.GetBlobContainerClient(ContainerName);
    }

    public async Task SaveAsync(Guid userId, Guid avatarId, ReadOnlyMemory<byte> content, CancellationToken cancellationToken)
    {
        await EnsureContainerAsync(cancellationToken);

        var options = new BlobUploadOptions
        {
            HttpHeaders = new BlobHttpHeaders { ContentType = AvatarFormat.ContentType },
            Conditions = new BlobRequestConditions { IfNoneMatch = ETag.All }
        };
        await BlobFor(userId, avatarId).UploadAsync(BinaryData.FromBytes(content), options, cancellationToken);
    }

    public async Task<Stream?> OpenReadAsync(Guid userId, Guid avatarId, CancellationToken cancellationToken)
    {
        try
        {
            var download = await BlobFor(userId, avatarId).DownloadStreamingAsync(cancellationToken: cancellationToken);
            return download.Value.Content;
        }
        catch (RequestFailedException exception) when (IsMissing(exception))
        {
            return null;
        }
    }

    public async Task DeleteAsync(Guid userId, Guid avatarId, CancellationToken cancellationToken)
    {
        await BlobFor(userId, avatarId).DeleteIfExistsAsync(cancellationToken: cancellationToken);
    }

    private BlobClient BlobFor(Guid userId, Guid avatarId) => _container.GetBlobClient($"{userId}/{avatarId}.webp");

    private static bool IsMissing(RequestFailedException exception) =>
        exception.ErrorCode == BlobErrorCode.BlobNotFound || exception.ErrorCode == BlobErrorCode.ContainerNotFound;

    private async Task EnsureContainerAsync(CancellationToken cancellationToken)
    {
        if (_containerReady)
            return;

        await _creationLock.WaitAsync(cancellationToken);
        try
        {
            if (_containerReady)
                return;

            await _container.CreateIfNotExistsAsync(cancellationToken: cancellationToken);
            _containerReady = true;
        }
        finally
        {
            _creationLock.Release();
        }
    }
}

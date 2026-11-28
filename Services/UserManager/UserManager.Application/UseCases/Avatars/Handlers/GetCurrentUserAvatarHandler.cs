using MediatR;
using UserManager.Application.Avatars;
using UserManager.Application.Common;
using UserManager.Application.UseCases.Avatars.Queries;
using UserManager.Domain.Interfaces;

namespace UserManager.Application.UseCases.Avatars.Handlers;

public sealed class GetCurrentUserAvatarHandler : IRequestHandler<GetCurrentUserAvatarQuery, Result<AvatarDownload>>
{
    private const string NotFoundMessage = "Foto não encontrada.";

    private readonly ICurrentUser _currentUser;
    private readonly IUserRepository _users;
    private readonly IAvatarStorage _storage;

    public GetCurrentUserAvatarHandler(ICurrentUser currentUser, IUserRepository users, IAvatarStorage storage)
    {
        _currentUser = currentUser;
        _users = users;
        _storage = storage;
    }

    public async Task<Result<AvatarDownload>> Handle(GetCurrentUserAvatarQuery query, CancellationToken cancellationToken)
    {
        var user = await _users.GetByIdAsync(_currentUser.UserId);

        if (user?.AvatarId is not { } avatarId)
            return Result<AvatarDownload>.NotFound(AvatarRules.FileField, NotFoundMessage);

        var content = await _storage.OpenReadAsync(user.Id, avatarId, cancellationToken);

        return content is null
            ? Result<AvatarDownload>.NotFound(AvatarRules.FileField, NotFoundMessage)
            : Result<AvatarDownload>.Success(new AvatarDownload(content, query.Version == avatarId));
    }
}

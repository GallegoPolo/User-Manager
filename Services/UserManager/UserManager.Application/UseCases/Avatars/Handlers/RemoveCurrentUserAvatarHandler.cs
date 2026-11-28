using MediatR;
using Microsoft.Extensions.Logging;
using UserManager.Application.Avatars;
using UserManager.Application.Common;
using UserManager.Application.UseCases.Avatars.Commands;
using UserManager.Domain.Interfaces;

namespace UserManager.Application.UseCases.Avatars.Handlers;

public sealed class RemoveCurrentUserAvatarHandler : IRequestHandler<RemoveCurrentUserAvatarCommand, Result<Unit>>
{
    private readonly ICurrentUser _currentUser;
    private readonly IUserRepository _users;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IAvatarStorage _storage;
    private readonly ILogger<RemoveCurrentUserAvatarHandler> _logger;

    public RemoveCurrentUserAvatarHandler(
        ICurrentUser currentUser,
        IUserRepository users,
        IUnitOfWork unitOfWork,
        IAvatarStorage storage,
        ILogger<RemoveCurrentUserAvatarHandler> logger)
    {
        _currentUser = currentUser;
        _users = users;
        _unitOfWork = unitOfWork;
        _storage = storage;
        _logger = logger;
    }

    public async Task<Result<Unit>> Handle(RemoveCurrentUserAvatarCommand command, CancellationToken cancellationToken)
    {
        var user = await _users.GetByIdAsync(_currentUser.UserId);

        if (user is null)
            return Result<Unit>.NotFound("Id", "Usuário não encontrado.");

        if (user.AvatarId is not { } avatarId)
            return Result<Unit>.Success(Unit.Value);

        user.RemoveAvatar();
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await _storage.TryDeleteAsync(user.Id, avatarId, _logger);

        return Result<Unit>.Success(Unit.Value);
    }
}

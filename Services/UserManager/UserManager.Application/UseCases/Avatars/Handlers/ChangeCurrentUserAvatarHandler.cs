using MediatR;
using Microsoft.Extensions.Logging;
using UserManager.Application.Avatars;
using UserManager.Application.Common;
using UserManager.Application.UseCases.Avatars.Commands;
using UserManager.Domain.Interfaces;

namespace UserManager.Application.UseCases.Avatars.Handlers;

public sealed class ChangeCurrentUserAvatarHandler : IRequestHandler<ChangeCurrentUserAvatarCommand, Result<Guid>>
{
    private readonly ICurrentUser _currentUser;
    private readonly IUserRepository _users;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IAvatarImageProcessor _processor;
    private readonly IAvatarStorage _storage;
    private readonly ILogger<ChangeCurrentUserAvatarHandler> _logger;

    public ChangeCurrentUserAvatarHandler(
        ICurrentUser currentUser,
        IUserRepository users,
        IUnitOfWork unitOfWork,
        IAvatarImageProcessor processor,
        IAvatarStorage storage,
        ILogger<ChangeCurrentUserAvatarHandler> logger)
    {
        _currentUser = currentUser;
        _users = users;
        _unitOfWork = unitOfWork;
        _processor = processor;
        _storage = storage;
        _logger = logger;
    }

    public async Task<Result<Guid>> Handle(ChangeCurrentUserAvatarCommand command, CancellationToken cancellationToken)
    {
        var user = await _users.GetByIdAsync(_currentUser.UserId);

        if (user is null)
            return Result<Guid>.NotFound("Id", "Usuário não encontrado.");

        using var upload = new MemoryStream();
        await command.Content.CopyToAsync(upload, cancellationToken);
        upload.Position = 0;

        var processed = await _processor.ProcessAsync(upload, cancellationToken);
        if (!processed.IsSuccess)
            return Result<Guid>.Failure(processed.Errors);

        var previousAvatarId = user.AvatarId;
        var avatarId = Guid.NewGuid();

        try
        {
            await _storage.SaveAsync(user.Id, avatarId, processed.Value!.Content, cancellationToken);
            user.ChangeAvatar(avatarId);
            await _unitOfWork.SaveChangesAsync(CancellationToken.None);
        }
        catch
        {
            await _storage.TryDeleteAsync(user.Id, avatarId, _logger);
            throw;
        }

        if (previousAvatarId is { } previous)
            await _storage.TryDeleteAsync(user.Id, previous, _logger);

        return Result<Guid>.Success(avatarId);
    }
}

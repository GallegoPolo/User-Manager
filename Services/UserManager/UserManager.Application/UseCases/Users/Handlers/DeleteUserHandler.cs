using MediatR;
using Microsoft.Extensions.Logging;
using UserManager.Application.Avatars;
using UserManager.Application.Common;
using UserManager.Application.UseCases.Users.Commands;
using UserManager.Domain.Interfaces;

namespace UserManager.Application.UseCases.Users.Handlers
{
    public class DeleteUserHandler : IRequestHandler<DeleteUserCommand, Result<bool>>
    {
        private readonly IUserRepository _repository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IAvatarStorage _avatarStorage;
        private readonly ILogger<DeleteUserHandler> _logger;

        public DeleteUserHandler(IUserRepository repository, IUnitOfWork unitOfWork, IAvatarStorage avatarStorage, ILogger<DeleteUserHandler> logger)
        {
            _repository = repository;
            _unitOfWork = unitOfWork;
            _avatarStorage = avatarStorage;
            _logger = logger;
        }

        public async Task<Result<bool>> Handle(DeleteUserCommand command, CancellationToken cancellationToken)
        {
            var user = await _repository.GetByIdAsync(command.Id);

            if (user == null)
                return Result<bool>.NotFound("Id", "Usuário não encontrado.");

            var avatarId = user.AvatarId;
            user.Delete();

            await _repository.DeleteAsync(user);
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            if (avatarId is { } avatar)
                await _avatarStorage.TryDeleteAsync(user.Id, avatar, _logger);

            return Result<bool>.Success(true);
        }
    }
}

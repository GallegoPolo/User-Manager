using MediatR;
using UserManager.Application.Common;

namespace UserManager.Application.UseCases.Avatars.Commands;

public sealed record ChangeCurrentUserAvatarCommand(Stream Content, long Length) : IRequest<Result<Guid>>;

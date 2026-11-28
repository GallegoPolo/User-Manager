using MediatR;
using UserManager.Application.Common;

namespace UserManager.Application.UseCases.Avatars.Commands;

public sealed record RemoveCurrentUserAvatarCommand : IRequest<Result<Unit>>;

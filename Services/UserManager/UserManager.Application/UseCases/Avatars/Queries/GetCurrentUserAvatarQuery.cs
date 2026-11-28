using MediatR;
using UserManager.Application.Common;

namespace UserManager.Application.UseCases.Avatars.Queries;

public sealed record GetCurrentUserAvatarQuery(Guid? Version) : IRequest<Result<AvatarDownload>>;

public sealed record AvatarDownload(Stream Content, bool IsRequestedVersion);

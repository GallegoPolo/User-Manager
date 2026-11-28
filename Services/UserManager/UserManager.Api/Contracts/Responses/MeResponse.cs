namespace UserManager.Api.Contracts.Responses;

public sealed record MeResponse(Guid Id, string Name, string Email, DateTime CreatedAt, Guid? AvatarVersion);

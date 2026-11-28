using FluentValidation;
using UserManager.Application.Avatars;
using UserManager.Application.UseCases.Avatars.Commands;

namespace UserManager.Application.UseCases.Avatars.Validators;

public sealed class ChangeCurrentUserAvatarCommandValidator : AbstractValidator<ChangeCurrentUserAvatarCommand>
{
    public ChangeCurrentUserAvatarCommandValidator()
    {
        RuleFor(x => x.Length)
            .Cascade(CascadeMode.Stop)
            .GreaterThan(0).WithMessage(AvatarRules.Missing)
            .LessThanOrEqualTo(AvatarRules.MaxUploadBytes).WithMessage(AvatarRules.TooLarge)
            .OverridePropertyName(AvatarRules.FileField);
    }
}

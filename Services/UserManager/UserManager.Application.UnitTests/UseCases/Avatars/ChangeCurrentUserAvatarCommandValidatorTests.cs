using UserManager.Application.Avatars;
using UserManager.Application.UseCases.Avatars.Commands;
using UserManager.Application.UseCases.Avatars.Validators;

namespace UserManager.Application.UnitTests.UseCases.Avatars;

public sealed class ChangeCurrentUserAvatarCommandValidatorTests
{
    private readonly ChangeCurrentUserAvatarCommandValidator _validator = new();

    [Fact]
    public void Validate_EmptyFile_FailsWithMissingMessageOnFileField()
    {
        // Act
        var result = _validator.Validate(new ChangeCurrentUserAvatarCommand(Stream.Null, 0));

        // Assert
        var error = Assert.Single(result.Errors);
        Assert.Equal((AvatarRules.FileField, AvatarRules.Missing), (error.PropertyName, error.ErrorMessage));
    }

    [Fact]
    public void Validate_FileAboveTwoMegabytes_FailsWithTooLargeMessageOnFileField()
    {
        // Act
        var result = _validator.Validate(new ChangeCurrentUserAvatarCommand(Stream.Null, AvatarRules.MaxUploadBytes + 1));

        // Assert
        var error = Assert.Single(result.Errors);
        Assert.Equal((AvatarRules.FileField, AvatarRules.TooLarge), (error.PropertyName, error.ErrorMessage));
    }

    [Fact]
    public void Validate_FileOfExactlyTwoMegabytes_Passes()
    {
        // Act
        var result = _validator.Validate(new ChangeCurrentUserAvatarCommand(Stream.Null, AvatarRules.MaxUploadBytes));

        // Assert
        Assert.True(result.IsValid);
    }
}

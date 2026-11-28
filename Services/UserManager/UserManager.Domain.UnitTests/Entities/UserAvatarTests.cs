using UserManager.Domain.Entities;
using UserManager.Domain.Exceptions;
using UserManager.Domain.ValueObjects;

namespace UserManager.Domain.UnitTests.Entities;

public sealed class UserAvatarTests
{
    [Fact]
    public void Provision_NewUser_HasNoAvatar()
    {
        // Act
        var user = NewUser();

        // Assert
        Assert.Null(user.AvatarId);
    }

    [Fact]
    public void ChangeAvatar_WithId_SetsAvatarId()
    {
        // Arrange
        var user = NewUser();
        var avatarId = Guid.NewGuid();

        // Act
        user.ChangeAvatar(avatarId);

        // Assert
        Assert.Equal(avatarId, user.AvatarId);
    }

    [Fact]
    public void ChangeAvatar_WithEmptyId_ThrowsAndKeepsCurrentAvatar()
    {
        // Arrange
        var user = NewUser();
        var current = Guid.NewGuid();
        user.ChangeAvatar(current);

        // Act
        var change = () => user.ChangeAvatar(Guid.Empty);

        // Assert
        Assert.Throws<DomainException>(change);
        Assert.Equal(current, user.AvatarId);
    }

    [Fact]
    public void ChangeAvatar_RaisesNoDomainEvent()
    {
        // Arrange
        var user = NewUser();

        // Act
        user.ChangeAvatar(Guid.NewGuid());

        // Assert
        Assert.Empty(user.DomainEvents);
    }

    [Fact]
    public void RemoveAvatar_WithAvatar_ClearsAvatarIdWithoutDomainEvent()
    {
        // Arrange
        var user = NewUser();
        user.ChangeAvatar(Guid.NewGuid());

        // Act
        user.RemoveAvatar();

        // Assert
        Assert.Null(user.AvatarId);
        Assert.Empty(user.DomainEvents);
    }

    [Fact]
    public void RemoveAvatar_WithoutAvatar_KeepsNullWithoutThrowing()
    {
        // Arrange
        var user = NewUser();

        // Act
        var remove = Record.Exception(user.RemoveAvatar);

        // Assert
        Assert.Null(remove);
        Assert.Null(user.AvatarId);
    }

    private static User NewUser()
    {
        var user = User.Provision("kc-ana", "Ana", Email.Create("ana@example.com"));
        user.ClearDomainEvents();
        return user;
    }
}

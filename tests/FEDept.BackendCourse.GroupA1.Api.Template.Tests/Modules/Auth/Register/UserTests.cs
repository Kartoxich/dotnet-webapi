using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Register;

public class UserTests
{
    [Fact]
    public void Register_WithConfirmationRequired_StartsPending()
    {
        User user = User.Register("a@b.c", "hash", requireConfirmation: true);

        Assert.Equal(UserStatus.Pending, user.Status);
        Assert.False(user.IsActive);
    }

    [Fact]
    public void Register_WithoutConfirmation_StartsActive()
    {
        User user = User.Register("a@b.c", "hash", requireConfirmation: false);

        Assert.Equal(UserStatus.Active, user.Status);
        Assert.True(user.IsActive);
    }

    [Fact]
    public void Register_CarriesEmailAndHashAsGiven()
    {
        User user = User.Register("a@b.c", "hash", requireConfirmation: true);

        Assert.Equal("a@b.c", user.Email);
        Assert.Equal("hash", user.PasswordHash);
    }

    [Fact]
    public void Register_GivesEveryUserItsOwnId()
    {
        User first = User.Register("a@b.c", "hash", requireConfirmation: true);
        User second = User.Register("a@b.c", "hash", requireConfirmation: true);

        Assert.NotEqual(Guid.Empty, first.Id);
        Assert.NotEqual(first.Id, second.Id);
    }
}

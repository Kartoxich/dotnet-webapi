using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using Xunit;
using static FEDept.BackendCourse.GroupA1.Api.Template.Tests.Infrastructure.Configuration.OptionsTestConfig;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Infrastructure.Configuration;

public class LoginOptionsTests
{
    [Fact]
    public void Valid_Binds() => Assert.True(Bind<LoginOptions>().EmailConfirmationEnabled);

    [Fact]
    public void MissingEmailConfirmationEnabled_Throws_NotSilentFalse() =>
        Assert.Contains("Login:EmailConfirmationEnabled",
            ErrorOf<LoginOptions>(("Login:EmailConfirmationEnabled", null)));

    [Fact]
    public void EmailConfirmationDisabled_IsAccepted() =>
        Assert.False(Bind<LoginOptions>(("Login:EmailConfirmationEnabled", "false")).EmailConfirmationEnabled);

    [Fact]
    public void MissingChallengeHmacKey_Throws() =>
        Assert.Contains("Login:ChallengeHmacKey", ErrorOf<LoginOptions>(("Login:ChallengeHmacKey", null)));
}

using Xunit;
using static FEDept.BackendCourse.GroupA1.Api.Template.Tests.Infrastructure.Configuration.OptionsTestConfig;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Infrastructure.Configuration;

/// <summary>Bad configuration must stop the host at start, not at the first request.</summary>
public class StartupValidationTests
{
    [Fact]
    public async Task ValidConfig_StartsHost() => await StartHostAsync();

    [Theory]
    [InlineData("Code:Key", null)]
    [InlineData("Code:Key", "too-short")]
    [InlineData("Jwt:AccessSecret", null)]
    [InlineData("Jwt:AccessSecret", "too-short")]
    [InlineData("Jwt:RefreshSecret", "too-short")]
    [InlineData("Login:ChallengeHmacKey", "too-short")]
    [InlineData("Audit:UnknownUserKey", "")]
    [InlineData("Registration:RequireConfirmation", null)]
    [InlineData("Registration:Method", null)]
    [InlineData("Login:EmailConfirmationEnabled", null)]
    [InlineData("Smtp:From", "nope")]
    public async Task BadKey_StopsStartup(string key, string? value)
    {
        // The host may wrap the validation failure in an AggregateException.
        Exception ex = await Assert.ThrowsAnyAsync<Exception>(() => StartHostAsync((key, value)));
        Assert.Contains(key.Split(':')[0], ex.ToString());
    }

    [Fact]
    public async Task SharedSecret_StopsStartup()
    {
        Exception ex = await Assert.ThrowsAnyAsync<Exception>(() =>
            StartHostAsync(("Code:Key", "access-0123456789abcdef-0123456789abc")));
        Assert.Contains("must all differ", ex.ToString());
    }
}

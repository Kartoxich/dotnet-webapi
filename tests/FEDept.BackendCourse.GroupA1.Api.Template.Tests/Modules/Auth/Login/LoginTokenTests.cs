using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Login;

public class LoginTokenTests
{
    [Fact]
    public void FormatThenParse_RoundTripsAttemptIdAndSecret()
    {
        Guid id = Guid.NewGuid();

        bool ok = LoginToken.TryParse(LoginToken.Format(id, "abc-_123"), out Guid parsedId, out string secret);

        Assert.True(ok);
        Assert.Equal(id, parsedId);
        Assert.Equal("abc-_123", secret);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("nodot")]
    [InlineData(".secret")]
    [InlineData("not-a-guid.secret")]
    [InlineData("00000000-0000-0000-0000-000000000000.secret")]
    public void TryParse_Malformed_ReturnsFalse(string? token)
        => Assert.False(LoginToken.TryParse(token, out _, out _));

    [Fact]
    public void TryParse_EmptySecret_ReturnsFalse()
        => Assert.False(LoginToken.TryParse($"{Guid.NewGuid()}.", out _, out _));
}

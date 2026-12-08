using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Jwt;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Jwt;

public class TokenPairIssuerTests
{
    private readonly JwtService _jwt = new(
        Options.Create(new JwtOptions
        {
            AccessSecret = "access-secret-access-secret-access-1234",
            RefreshSecret = "refresh-secret-refresh-secret-refresh-1234",
            Issuer = "test-issuer",
            Audience = "test-audience",
        }),
        new FakeTimeProvider(DateTimeOffset.UtcNow));

    [Fact]
    public void Issue_ReturnsAccessAndRefreshTokensForTheSameUser()
    {
        var userId = Guid.NewGuid();

        var pair = new TokenPairIssuer(_jwt).Issue(userId);

        Assert.Equal(userId, _jwt.ValidateAccess(pair.Access).UserId);
        Assert.Equal(userId, _jwt.ValidateRefresh(pair.Refresh).UserId);
    }

    [Fact]
    public void Issue_AccessAndRefreshAreDifferentTokens()
    {
        var pair = new TokenPairIssuer(_jwt).Issue(Guid.NewGuid());

        Assert.NotEqual(pair.Access, pair.Refresh);
    }

    [Fact]
    public void Issue_ForDifferentUsers_GivesDifferentTokens()
    {
        var issuer = new TokenPairIssuer(_jwt);

        Assert.NotEqual(issuer.Issue(Guid.NewGuid()), issuer.Issue(Guid.NewGuid()));
    }
}

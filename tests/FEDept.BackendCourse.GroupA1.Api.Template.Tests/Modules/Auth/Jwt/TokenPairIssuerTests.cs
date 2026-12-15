using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Jwt;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Jwt;

public class TokenPairIssuerTests
{
    private readonly JwtService _jwt = TestJwt.Create(new FakeTimeProvider(DateTimeOffset.UtcNow));

    [Fact]
    public void Issue_ReturnsAccessAndRefreshTokensForTheSameUser()
    {
        var userId = Guid.NewGuid();

        var pair = Issued(new TokenPairIssuer(_jwt).Issue(userId));

        Assert.Equal(userId, _jwt.ValidateAccess(pair.Access).UserId);
        Assert.Equal(userId, _jwt.ValidateRefresh(pair.Refresh).UserId);
    }

    [Fact]
    public void Issue_AccessAndRefreshAreDifferentTokens()
    {
        var pair = Issued(new TokenPairIssuer(_jwt).Issue(Guid.NewGuid()));

        Assert.NotEqual(pair.Access, pair.Refresh);
    }

    [Fact]
    public void Issue_ForDifferentUsers_GivesDifferentTokens()
    {
        var issuer = new TokenPairIssuer(_jwt);

        Assert.NotEqual(Issued(issuer.Issue(Guid.NewGuid())), Issued(issuer.Issue(Guid.NewGuid())));
    }

    [Fact]
    public void Issue_WhenSigningThrows_ReturnsTheFailureInsteadOfThrowing()
    {
        var error = new InvalidOperationException("signing");

        var result = new TokenPairIssuer(new ThrowingJwt(error)).Issue(Guid.NewGuid());

        Assert.Same(error, Assert.IsType<TokenIssueResult.Failed>(result).Error);
    }

    private static TokenPair Issued(TokenIssueResult result) =>
        Assert.IsType<TokenIssueResult.Issued>(result).Tokens;

    private sealed class ThrowingJwt(Exception error) : IJwtService
    {
        public string IssueAccess(Guid userId) => throw error;
        public string IssueRefresh(Guid userId) => throw error;
        public JwtCheckResult ValidateAccess(string? token) => throw new NotSupportedException();
        public JwtCheckResult ValidateRefresh(string? token) => throw new NotSupportedException();
    }
}

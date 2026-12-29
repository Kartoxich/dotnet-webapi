using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Jwt;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Jwt;

public sealed class JwtServiceTests
{
    private const string AccessSecret = "access-secret-access-secret-access-1234";
    private const string RefreshSecret = "refresh-secret-refresh-secret-refresh-1234";
    private const string Issuer = "test-issuer";
    private const string Audience = "test-audience";

    private static readonly TimeSpan Skew = TimeSpan.FromSeconds(30);

    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly Guid _userId = Guid.NewGuid();

    private JwtService Create(
        string access = AccessSecret, string refresh = RefreshSecret, string issuer = Issuer, string audience = Audience) =>
        new(Options.Create(new JwtOptions
        {
            AccessSecret = access,
            RefreshSecret = refresh,
            Issuer = issuer,
            Audience = audience
        }), _clock);

    private DateTime Now => _clock.GetUtcNow().UtcDateTime;

    private string Forge(
        string secret = AccessSecret,
        string? sub = null,
        string? tokenUse = "access",
        string issuer = Issuer,
        string audience = Audience,
        DateTime? expires = null,
        bool noExpiry = false,
        DateTime? notBefore = null,
        bool noIssuedAt = false)
    {
        var claims = new List<Claim> { new(JwtRegisteredClaimNames.Sub, sub ?? _userId.ToString()) };
        if (tokenUse is not null)
        {
            claims.Add(new Claim(JwtService.TokenUseClaim, tokenUse));
        }

        if (!noIssuedAt)
        {
            claims.Add(new Claim(JwtRegisteredClaimNames.Iat,
                EpochTime.GetIntDate(Now).ToString(), ClaimValueTypes.Integer64));
        }

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)), SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer, audience, claims, notBefore,
            noExpiry ? null : expires ?? Now.AddMinutes(5), credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static JwtSecurityToken Decode(string token) => new JwtSecurityTokenHandler().ReadJwtToken(token);

    private static string Base64Url(string text) => Base64UrlEncoder.Encode(text);

    [Fact]
    public void Access_RoundTrip()
    {
        var sut = Create();

        var result = sut.ValidateAccess(sut.IssueAccess(_userId));

        Assert.True(result.IsValid);
        Assert.Equal(_userId, result.UserId);
        Assert.Null(result.Failure);
    }

    [Fact]
    public void Refresh_RoundTrip()
    {
        var sut = Create();

        var result = sut.ValidateRefresh(sut.IssueRefresh(_userId));

        Assert.True(result.IsValid);
        Assert.Equal(_userId, result.UserId);
    }

    [Theory]
    [InlineData(false, "access")]
    [InlineData(true, "refresh")]
    public void Issued_HasExactlyTheSixClaims(bool refresh, string tokenUse)
    {
        var sut = Create();
        var jwt = Decode(refresh ? sut.IssueRefresh(_userId) : sut.IssueAccess(_userId));

        var names = jwt.Payload.Keys.OrderBy(k => k).ToArray();

        Assert.Equal(new[] { "aud", "exp", "iat", "iss", "sub", "token_use" }, names);
        Assert.Equal(tokenUse, jwt.Payload["token_use"]);
        Assert.Equal(_userId.ToString(), jwt.Payload["sub"]);
        Assert.Equal(Issuer, jwt.Payload["iss"]);
        Assert.Equal(HmacName, jwt.Header.Alg);
    }

    private const string HmacName = "HS256";

    [Theory]
    [InlineData(false, 900)]
    [InlineData(true, 2_592_000)]
    public void Issued_Lifetime(bool refresh, long seconds)
    {
        var sut = Create();
        var jwt = Decode(refresh ? sut.IssueRefresh(_userId) : sut.IssueAccess(_userId));

        var iat = Convert.ToInt64(jwt.Payload["iat"]);
        var exp = Convert.ToInt64(jwt.Payload["exp"]);

        Assert.Equal(seconds, exp - iat);
        Assert.Equal(_clock.GetUtcNow().ToUnixTimeSeconds(), iat);
    }

    [Fact]
    public void Expired_AfterExpPlusSkew()
    {
        var sut = Create();
        var token = sut.IssueAccess(_userId);

        _clock.Advance(JwtService.AccessLifetime - TimeSpan.FromSeconds(1));
        Assert.True(sut.ValidateAccess(token).IsValid);

        _clock.Advance(Skew + TimeSpan.FromSeconds(2));
        Assert.Equal(TokenFailure.Expired, sut.ValidateAccess(token).Failure);
    }

    [Fact]
    public void WrongKey_IsSignature()
    {
        var other = Create(
            access: "other-access-other-access-other-1234567",
            refresh: "other-refresh-other-refresh-other-1234567");
        var token = other.IssueAccess(_userId);

        Assert.Equal(TokenFailure.Signature, Create().ValidateAccess(token).Failure);
    }

    [Fact]
    public void TamperedPayload_IsRejected()
    {
        var sut = Create();
        var parts = sut.IssueAccess(_userId).Split('.');
        var payload = Encoding.UTF8.GetString(Base64UrlEncoder.DecodeBytes(parts[1]))
            .Replace(_userId.ToString(), Guid.NewGuid().ToString());
        var tampered = $"{parts[0]}.{Base64Url(payload)}.{parts[2]}";

        Assert.Equal(TokenFailure.Signature, sut.ValidateAccess(tampered).Failure);
    }

    [Fact]
    public void AlgNone_IsRejected()
    {
        var sut = Create();
        var payload = $$"""{"sub":"{{_userId}}","iss":"{{Issuer}}","aud":"{{Audience}}","token_use":"access","exp":{{_clock.GetUtcNow().AddMinutes(5).ToUnixTimeSeconds()}}}""";
        var token = $"{Base64Url("""{"alg":"none","typ":"JWT"}""")}.{Base64Url(payload)}.";

        var result = sut.ValidateAccess(token);

        Assert.False(result.IsValid);
        Assert.NotNull(result.Failure);
    }

    [Fact]
    public void RefreshToken_OnAccessValidator_IsSignature()
    {
        var sut = Create();

        Assert.Equal(TokenFailure.Signature, sut.ValidateAccess(sut.IssueRefresh(_userId)).Failure);
        Assert.Equal(TokenFailure.Signature, sut.ValidateRefresh(sut.IssueAccess(_userId)).Failure);
    }

    [Fact]
    public void ValidSignatureWrongTokenUse_IsTokenUse()
    {
        var sut = Create();

        Assert.Equal(TokenFailure.TokenUse, sut.ValidateAccess(Forge(tokenUse: "refresh")).Failure);
        Assert.Equal(TokenFailure.TokenUse, sut.ValidateAccess(Forge(tokenUse: null)).Failure);
        Assert.Equal(TokenFailure.TokenUse, sut.ValidateRefresh(Forge(RefreshSecret, tokenUse: "access")).Failure);
    }

    [Fact]
    public void WrongIssuerOrAudience_IsClaims()
    {
        var sut = Create();

        Assert.Equal(TokenFailure.Claims, sut.ValidateAccess(Forge(issuer: "evil")).Failure);
        Assert.Equal(TokenFailure.Claims, sut.ValidateAccess(Forge(audience: "evil")).Failure);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void BlankToken_IsMissing(string? token)
    {
        var sut = Create();

        Assert.Equal(TokenFailure.Missing, sut.ValidateAccess(token).Failure);
        Assert.Equal(TokenFailure.Missing, sut.ValidateRefresh(token).Failure);
    }

    [Theory]
    [InlineData("not.a.jwt")]
    [InlineData("abc")]
    public void NotAJwt_IsMalformed(string token) =>
        Assert.Equal(TokenFailure.Malformed, Create().ValidateAccess(token).Failure);

    [Theory]
    [InlineData("not-a-guid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public void BadSub_IsClaims(string sub) =>
        Assert.Equal(TokenFailure.Claims, Create().ValidateAccess(Forge(sub: sub)).Failure);

    [Fact]
    public void NoExp_IsClaims() =>
        Assert.Equal(TokenFailure.Claims, Create().ValidateAccess(Forge(noExpiry: true)).Failure);

    [Fact]
    public void FutureNbf_IsClaims() =>
        Assert.Equal(
            TokenFailure.Claims,
            Create().ValidateAccess(Forge(notBefore: Now.AddMinutes(2), expires: Now.AddMinutes(10))).Failure);

    [Fact]
    public void Garbage_NeverThrows_IsMalformed()
    {
        var sut = Create();
        var validHeader = Base64Url("""{"alg":"HS256","typ":"JWT"}""");
        var inputs = new[]
        {
            "a.b.c",
            "!!!.!!!.!!!",
            $"{validHeader}.{Base64Url("not json")}.sig",
            "a.b.c.d.e",
            new string('a', 300_000)
        };

        foreach (var input in inputs)
        {
            Assert.Equal(TokenFailure.Malformed, sut.ValidateAccess(input).Failure);
            Assert.Equal(TokenFailure.Malformed, sut.ValidateRefresh(input).Failure);
        }
    }

    [Fact]
    public void TokenWithoutIssuedAt_IsRejected() =>
        Assert.Equal(TokenFailure.Claims, Create().ValidateAccess(Forge(noIssuedAt: true)).Failure);

    [Fact]
    public void Skew_25sInside_35sOutside()
    {
        var sut = Create();
        var exp = Now.AddMinutes(5);
        var token = Forge(expires: exp);

        _clock.SetUtcNow(new DateTimeOffset(exp, TimeSpan.Zero) + TimeSpan.FromSeconds(25));
        Assert.True(sut.ValidateAccess(token).IsValid);

        _clock.SetUtcNow(new DateTimeOffset(exp, TimeSpan.Zero) + TimeSpan.FromSeconds(35));
        Assert.Equal(TokenFailure.Expired, sut.ValidateAccess(token).Failure);
    }
}

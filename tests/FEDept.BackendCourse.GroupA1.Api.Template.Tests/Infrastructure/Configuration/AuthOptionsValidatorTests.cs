using Microsoft.Extensions.Options;
using Xunit;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Infrastructure.Configuration;

public class AuthOptionsValidatorTests
{
    private const string CodeKey = "code-key-0123456789abcdef-0123456789";
    private const string Access = "access-0123456789abcdef-0123456789abc";
    private const string Refresh = "refresh-0123456789abcdef-0123456789ab";
    private const string Hmac = "hmac-0123456789abcdef-0123456789abcdef";

    private static IOptions<CodeOptions> Code() => Options.Create(new CodeOptions
    {
        MaxAttempts = 5, PerMinute = 10, TtlMinutes = 10, Key = CodeKey,
    });

    private static JwtOptions Jwt(
        string access = Access, string refresh = Refresh,
        string issuer = "iss", string audience = "aud") => new()
    {
        AccessSecret = access, RefreshSecret = refresh, Issuer = issuer, Audience = audience,
    };

    private static LoginOptions Login(
        string hmac = Hmac, string method = "otp", string origin = "http://localhost:3000",
        int perMinute = 30) => new()
    {
        ChallengeHmacKey = hmac, EmailConfirmationEnabled = true,
        EmailConfirmationMethod = method, FrontendOrigin = origin, PerMinute = perMinute,
    };

    private static ValidateOptionsResult ValidateJwt(JwtOptions o) =>
        new JwtOptionsValidator(Code()).Validate(null, o);

    private static ValidateOptionsResult ValidateLogin(LoginOptions o, JwtOptions? jwt = null) =>
        new LoginOptionsValidator(Code(), Options.Create(jwt ?? Jwt())).Validate(null, o);

    [Fact]
    public void Jwt_Valid_Succeeds() => Assert.True(ValidateJwt(Jwt()).Succeeded);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void SecretRules_EmptyOrNull_Invalid(string? secret) =>
        Assert.False(SecretRules.IsValid(secret));

    [Fact]
    public void SecretRules_31Bytes_Invalid() => Assert.False(SecretRules.IsValid(new string('a', 31)));

    [Fact]
    public void SecretRules_32Bytes_Valid() => Assert.True(SecretRules.IsValid(new string('a', 32)));

    [Fact]
    public void SecretRules_CountsBytesNotChars() =>
        // 16 two-byte chars = 16 chars but 32 bytes
        Assert.True(SecretRules.IsValid(new string('é', 16)));

    [Fact]
    public void Jwt_MissingSecret_FailsWithoutThrowing()
    {
        var result = ValidateJwt(Jwt(access: null!));

        Assert.True(result.Failed);
        Assert.Contains(result.Failures!, f => f.Contains("Jwt:AccessSecret"));
    }

    [Fact]
    public void Jwt_AccessEqualsRefresh_Fails() =>
        Assert.True(ValidateJwt(Jwt(refresh: Access)).Failed);

    [Fact]
    public void Jwt_SecretEqualsCodeKey_Fails() =>
        Assert.True(ValidateJwt(Jwt(access: CodeKey)).Failed);

    [Theory]
    [InlineData("", "aud")]
    [InlineData("iss", " ")]
    public void Jwt_EmptyIssuerOrAudience_Fails(string issuer, string audience) =>
        Assert.True(ValidateJwt(Jwt(issuer: issuer, audience: audience)).Failed);

    [Fact]
    public void Login_Valid_Succeeds() => Assert.True(ValidateLogin(Login()).Succeeded);

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Login_NonPositivePerMinute_Fails(int perMinute) =>
        Assert.True(ValidateLogin(Login(perMinute: perMinute)).Failed);

    [Theory]
    [InlineData("otp")]
    [InlineData("magic_link")]
    public void Login_AllowedMethods_Succeed(string method) =>
        Assert.True(ValidateLogin(Login(method: method)).Succeeded);

    [Theory]
    [InlineData("")]
    [InlineData("sms")]
    [InlineData("MagicLink")]
    public void Login_BadMethod_Fails(string method) =>
        Assert.True(ValidateLogin(Login(method: method)).Failed);

    [Theory]
    [InlineData("")]
    [InlineData("localhost:3000")]
    [InlineData("ftp://localhost")]
    [InlineData("http://localhost:3000/")]
    [InlineData("http://localhost:3000/app")]
    [InlineData("http://localhost:3000?x=1")]
    public void Login_BadOrigin_Fails(string origin) =>
        Assert.True(ValidateLogin(Login(origin: origin)).Failed);

    [Theory]
    [InlineData("https://app.example.com")]
    [InlineData("http://localhost:3000")]
    public void Login_GoodOrigin_Succeeds(string origin) =>
        Assert.True(ValidateLogin(Login(origin: origin)).Succeeded);

    [Fact]
    public void Login_ShortHmacKey_Fails() => Assert.True(ValidateLogin(Login(hmac: "short")).Failed);

    [Theory]
    [InlineData(Access)]
    [InlineData(Refresh)]
    [InlineData(CodeKey)]
    public void Login_HmacKeyReusesAnotherSecret_Fails(string reused) =>
        Assert.True(ValidateLogin(Login(hmac: reused)).Failed);
}

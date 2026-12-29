using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Jwt;

public sealed class JwtService : IJwtService
{
    public const string TokenUseClaim = "token_use";

    public static readonly TimeSpan AccessLifetime = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan RefreshLifetime = TimeSpan.FromDays(30);

    private static readonly TimeSpan ClockSkew = TimeSpan.FromSeconds(30);

    private readonly JwtOptions _options;
    private readonly JwtSecurityTokenHandler _handler = new() { MapInboundClaims = false };
    private readonly SigningCredentials _accessCredentials;
    private readonly SigningCredentials _refreshCredentials;
    private readonly TimeProvider _timeProvider;
    private readonly TokenValidationParameters _accessParameters;
    private readonly TokenValidationParameters _refreshParameters;

    public JwtService(IOptions<JwtOptions> options, TimeProvider timeProvider)
    {
        _options = options.Value;
        _timeProvider = timeProvider;
        _accessCredentials = Credentials(_options.AccessSecret);
        _refreshCredentials = Credentials(_options.RefreshSecret);
        _accessParameters = Parameters(_accessCredentials.Key);
        _refreshParameters = Parameters(_refreshCredentials.Key);
    }

    public string IssueAccess(Guid userId) =>
        Issue(userId, TokenKind.Access, _accessCredentials, AccessLifetime);

    public string IssueRefresh(Guid userId) =>
        Issue(userId, TokenKind.Refresh, _refreshCredentials, RefreshLifetime);

    public JwtCheckResult ValidateAccess(string? token) =>
        Validate(token, _accessParameters, TokenKind.Access);

    public JwtCheckResult ValidateRefresh(string? token) =>
        Validate(token, _refreshParameters, TokenKind.Refresh);

    private JwtCheckResult Validate(string? token, TokenValidationParameters parameters, TokenKind expected)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return JwtCheckResult.Fail(TokenFailure.Missing);
        }

        ClaimsPrincipal principal;
        try
        {
            principal = _handler.ValidateToken(token, parameters, out _);
        }
        catch (Exception ex) when (ex is SecurityTokenException or ArgumentException)
        {
            // Most specific first: KeyNotFound derives from InvalidSignature. NotYetValid does NOT derive
            // from InvalidLifetime, so it is listed explicitly.
            return JwtCheckResult.Fail(ex switch
            {
                SecurityTokenExpiredException => TokenFailure.Expired,
                SecurityTokenInvalidSignatureException
                    or SecurityTokenSignatureKeyNotFoundException
                    or SecurityTokenInvalidAlgorithmException => TokenFailure.Signature,
                SecurityTokenInvalidIssuerException
                    or SecurityTokenInvalidAudienceException
                    or SecurityTokenNoExpirationException
                    or SecurityTokenNotYetValidException
                    or SecurityTokenInvalidLifetimeException => TokenFailure.Claims,
                _ => TokenFailure.Malformed
            });
        }

        // Signature is already proven here, so token_use is trustworthy.
        if (principal.FindFirst(TokenUseClaim)?.Value != expected.ToClaimValue())
        {
            return JwtCheckResult.Fail(TokenFailure.TokenUse);
        }

        if (!long.TryParse(principal.FindFirst(JwtRegisteredClaimNames.Iat)?.Value, CultureInfo.InvariantCulture, out _))
        {
            return JwtCheckResult.Fail(TokenFailure.Claims);
        }

        return Guid.TryParse(principal.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId)
               && userId != Guid.Empty
            ? JwtCheckResult.Success(userId)
            : JwtCheckResult.Fail(TokenFailure.Claims);
    }

    private string Issue(Guid userId, TokenKind kind, SigningCredentials credentials, TimeSpan lifetime)
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new Claim(TokenUseClaim, kind.ToClaimValue()),
            new Claim(JwtRegisteredClaimNames.Iat, EpochTime.GetIntDate(now).ToString(CultureInfo.InvariantCulture),
                ClaimValueTypes.Integer64)
        };

        // notBefore: null -> no "nbf" claim. Plan allows exactly: sub, iss, aud, iat, exp, token_use.
        var token = new JwtSecurityToken(
            _options.Issuer,
            _options.Audience,
            claims,
            notBefore: null,
            expires: now.Add(lifetime),
            signingCredentials: credentials);

        return _handler.WriteToken(token);
    }

    private static SigningCredentials Credentials(string secret) =>
        new(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)), SecurityAlgorithms.HmacSha256);

    private TokenValidationParameters Parameters(SecurityKey key) => new()
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = key,
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        RequireSignedTokens = true,
        ValidateIssuer = true,
        ValidIssuer = _options.Issuer,
        ValidateAudience = true,
        ValidAudience = _options.Audience,
        ValidateLifetime = true,
        RequireExpirationTime = true,
        ClockSkew = ClockSkew,
        // This library version has no TimeProvider setting, so lifetime is checked against our clock.
        LifetimeValidator = ValidateLifetime
    };

    private bool ValidateLifetime(
        DateTime? notBefore, DateTime? expires, SecurityToken token, TokenValidationParameters parameters)
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        if (expires is null)
        {
            throw new SecurityTokenNoExpirationException("Token has no exp claim.");
        }

        if (notBefore is not null && notBefore.Value - ClockSkew > now)
        {
            throw new SecurityTokenNotYetValidException("Token is not valid yet.");
        }

        if (expires.Value + ClockSkew <= now)
        {
            throw new SecurityTokenExpiredException("Token is expired.");
        }

        return true;
    }
}

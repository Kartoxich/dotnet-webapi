using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Jwt;

public sealed class JwtService(IOptions<JwtOptions> options, TimeProvider timeProvider) : IJwtService
{
    public const string TokenUseClaim = "token_use";

    public static readonly TimeSpan AccessLifetime = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan RefreshLifetime = TimeSpan.FromDays(30);

    private readonly JwtOptions _options = options.Value;
    private readonly JwtSecurityTokenHandler _handler = new();
    private readonly SigningCredentials _accessCredentials = Credentials(options.Value.AccessSecret);
    private readonly SigningCredentials _refreshCredentials = Credentials(options.Value.RefreshSecret);

    public string IssueAccess(Guid userId) =>
        Issue(userId, TokenKind.Access, _accessCredentials, AccessLifetime);

    public string IssueRefresh(Guid userId) =>
        Issue(userId, TokenKind.Refresh, _refreshCredentials, RefreshLifetime);

    public JwtCheckResult ValidateAccess(string? token) =>
        throw new NotImplementedException("Phase 3 Step 3");

    public JwtCheckResult ValidateRefresh(string? token) =>
        throw new NotImplementedException("Phase 3 Step 3");

    private string Issue(Guid userId, TokenKind kind, SigningCredentials credentials, TimeSpan lifetime)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;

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
}

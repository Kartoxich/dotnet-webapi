using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Encodings.Web;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Session;

public sealed class SessionAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    SessionVerifier verifier,
    IAuthAudit audit)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    private SessionResult? _sessionResult;

    /// <summary>
    /// Decides is this is known user
    /// </summary>
    /// <returns>Result of authentication</returns>
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (Context.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is not null)
        {
            return AuthenticateResult.NoResult();
        }

        var token = Request.Cookies[AuthCookies.AccessName];
        _sessionResult = await verifier.VerifyAccessAsync(token, Context.RequestAborted);

        switch (_sessionResult)
        {
            case SessionResult.Invalid { Reason: TokenFailure.Missing }:
                return AuthenticateResult.NoResult();
            case SessionResult.Invalid:
                return AuthenticateResult.Fail("Invalid session");
            case SessionResult.Unavailable unavailable:
                return AuthenticateResult.Fail(unavailable.Error);
            case SessionResult.Valid valid:
                var claim = new Claim(JwtRegisteredClaimNames.Sub, valid.UserId.ToString());
                var identity = new ClaimsIdentity([claim], Scheme.Name);
                var principal = new ClaimsPrincipal(identity);
                var ticket = new AuthenticationTicket(principal, Scheme.Name);
                return AuthenticateResult.Success(ticket);
            default:
                throw new InvalidOperationException($"Unhandled session result {_sessionResult.GetType().Name}");
        }
    }

    /// <summary>
    /// Define response to the client
    /// </summary>
    /// <returns>The response</returns>
    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        switch (_sessionResult)
        {
            case SessionResult.Unavailable unavailable:
                audit.Write(LogLevel.Error, AuthAuditEvents.AccessUnavailable, exception: unavailable.Error);
                await AuthProblems.ServiceUnavailable().ExecuteAsync(Context);
                break;
            case SessionResult.Invalid invalid:
                audit.Write(LogLevel.Warning, AuthAuditEvents.AccessRejected, new AuditFields(
                    UserId: invalid.UserId is { } id ? id : default(AuditUserId?), Reason: invalid.Reason.ToAuditReason()));
                await AuthProblems.InvalidSession().ExecuteAsync(Context);
                break;
            default:
                await AuthProblems.InvalidSession().ExecuteAsync(Context);
                break;
        }
    }
}

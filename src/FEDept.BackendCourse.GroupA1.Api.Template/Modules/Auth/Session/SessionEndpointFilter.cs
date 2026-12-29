using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Session;

public sealed class SessionEndpointFilter(
    SessionVerifier session,
    IAuthAudit audit) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        HttpContext http = context.HttpContext;
        string? token = http.Request.Cookies[AuthCookies.AccessName];

        SessionResult verified = await session.VerifyAccessAsync(token, http.RequestAborted);

        switch (verified)
        {
            case SessionResult.Valid valid:
                http.User = new ClaimsPrincipal(new ClaimsIdentity(
                    [new Claim(JwtRegisteredClaimNames.Sub, valid.UserId.ToString())],
                    authenticationType: "session"));
                return await next(context);

            case SessionResult.Invalid invalid:
                audit.Write(LogLevel.Warning, AuthAuditEvents.AccessRejected, new AuditFields(
                    UserId: invalid.UserId is { } id ? id : default(AuditUserId?), Reason: invalid.Reason.ToAuditReason()));
                return AuthProblems.InvalidSession();

            case SessionResult.Unavailable unavailable:
                audit.Write(LogLevel.Error, AuthAuditEvents.AccessUnavailable, exception: unavailable.Error);
                return AuthProblems.ServiceUnavailable();

            default:
                throw new InvalidOperationException($"Unhandled session result {verified.GetType().Name}");
        }
    }
}

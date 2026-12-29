using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;

public sealed class HttpsOnlyMiddleware(RequestDelegate next, IAuthAudit audit)
{
    public async Task InvokeAsync(HttpContext http)
    {
        if (http.Request.IsHttps || !http.Request.Path.StartsWithSegments("/auth"))
        {
            await next(http);
            return;
        }

        audit.Write(LogLevel.Warning, AuthAuditEvents.RequestRejected, new AuditFields(Reason: "https_required"));
        await AuthProblem.Response(AuthErrorTypes.HttpsRequired, "HTTPS is required", StatusCodes.Status400BadRequest)
            .ExecuteAsync(http);
    }
}

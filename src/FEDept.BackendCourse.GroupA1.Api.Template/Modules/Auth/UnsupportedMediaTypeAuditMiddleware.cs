namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;

public sealed class UnsupportedMediaTypeAuditMiddleware(RequestDelegate next, IAuthAudit audit)
{
    public async Task InvokeAsync(HttpContext http)
    {
        await next(http);

        if (http.Response.StatusCode == StatusCodes.Status415UnsupportedMediaType
            && http.Request.Path.StartsWithSegments("/auth"))
        {
            audit.Write(LogLevel.Warning, AuthAuditEvents.RequestRejected,
                new AuditFields(Reason: "unsupported_media_type"));
        }
    }
}

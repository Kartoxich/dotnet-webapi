using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using Microsoft.AspNetCore.Diagnostics;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Errors;

public sealed class BadRequestExceptionHandler(IProblemDetailsService problems, IAuthAudit audit) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken ct)
    {
        if (exception is not BadHttpRequestException bad) return false;

        if (http.Request.Path.StartsWithSegments("/auth"))
        {
            audit.Write(LogLevel.Warning, AuthAuditEvents.RequestRejected, new AuditFields(Reason: "unreadable_request"));
        }

        http.Response.StatusCode = bad.StatusCode;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            Exception = exception,
            ProblemDetails = { Status = bad.StatusCode, Title = "Request is not valid" },
        });
    }
}

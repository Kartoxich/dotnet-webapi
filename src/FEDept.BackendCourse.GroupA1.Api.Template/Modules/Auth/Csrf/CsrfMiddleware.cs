using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using Microsoft.Extensions.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Csrf;

public sealed class CsrfMiddleware(
    RequestDelegate next,
    IOptions<CorsOptions> options,
    IAuthAudit audit)
{
    public const string HeaderName = "X-CSRF-Protection";
    public const string HeaderValue = "1";
    public const string OriginReason = "origin";
    public const string HeaderReason = "header";

    private readonly string? _trustedOrigin = string.IsNullOrWhiteSpace(options.Value.TrustedOrigin)
        ? null
        : options.Value.TrustedOrigin;

    public async Task InvokeAsync(HttpContext http)
    {
        string? rejection = IsSafeMethod(http.Request.Method) ? null : Check(http.Request);
        if (rejection is null)
        {
            await next(http);
            return;
        }

        audit.Write(LogLevel.Warning, AuthAuditEvents.CsrfRejected, new AuditFields(Reason: rejection));
        await AuthProblem.Response(AuthErrorTypes.CsrfRejected, "Request rejected", StatusCodes.Status403Forbidden)
            .ExecuteAsync(http);
    }

    private string? Check(HttpRequest request)
    {
        string? origin = request.Headers.Origin.ToString();
        bool hasOrigin = !string.IsNullOrEmpty(origin);

        if (_trustedOrigin is null)
        {
            string own = $"{request.Scheme}://{request.Host}";
            return !hasOrigin || string.Equals(origin, own, StringComparison.Ordinal) ? null : OriginReason;
        }

        if (!string.Equals(origin, _trustedOrigin, StringComparison.Ordinal))
        {
            return OriginReason;
        }

        return string.Equals(request.Headers[HeaderName].ToString(), HeaderValue, StringComparison.Ordinal)
            ? null
            : HeaderReason;
    }

    private static bool IsSafeMethod(string method) =>
        HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method);
}

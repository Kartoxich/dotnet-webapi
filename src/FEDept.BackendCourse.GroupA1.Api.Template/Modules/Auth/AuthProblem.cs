using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using Microsoft.AspNetCore.Mvc;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;

public static class AuthProblem
{
    private static readonly Dictionary<string, string> Codes = new()
    {
        [AuthErrorTypes.InvalidCredentials] = "invalid_credentials",
        [AuthErrorTypes.InvalidSession] = "invalid_session",
        [AuthErrorTypes.CsrfRejected] = "csrf_rejected",
    };

    public static Dictionary<string, string> RetryAfter(TimeSpan wait) =>
        new() { ["Retry-After"] = ((int)Math.Ceiling(wait.TotalSeconds)).ToString() };

    public static IResult Response(
        string type,
        string title,
        int status,
        IReadOnlyDictionary<string, string>? headers = null,
        string? detail = null) =>
        new AuthProblemResult(type, title, status, headers, detail);

    private sealed class AuthProblemResult(
        string type,
        string title,
        int status,
        IReadOnlyDictionary<string, string>? headers,
        string? detail) : IResult, IStatusCodeHttpResult, IContentTypeHttpResult, IValueHttpResult
    {
        public int? StatusCode => status;

        public string? ContentType => "application/problem+json";

        public object? Value => new ProblemDetails
        {
            Title = title,
            Detail = detail,
            Type = type,
            Status = status,
            Extensions = Extensions(),
        };

        private Dictionary<string, object?> Extensions() =>
            Codes.TryGetValue(type, out string? code) ? new() { ["code"] = code } : [];

        public Task ExecuteAsync(HttpContext httpContext)
        {
            if (headers is not null)
            {
                foreach (var (name, value) in headers)
                {
                    httpContext.Response.Headers[name] = value;
                }
            }

            return Results.Problem(title: title, detail: detail, type: type, statusCode: status, extensions: Extensions())
                .ExecuteAsync(httpContext);
        }
    }
}

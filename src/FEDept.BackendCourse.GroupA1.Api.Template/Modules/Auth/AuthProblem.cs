using Microsoft.AspNetCore.Mvc;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;

public static class AuthProblem
{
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
        };

        public Task ExecuteAsync(HttpContext httpContext)
        {
            if (headers is not null)
            {
                foreach (var (name, value) in headers)
                {
                    httpContext.Response.Headers[name] = value;
                }
            }

            return Results.Problem(title: title, detail: detail, type: type, statusCode: status)
                .ExecuteAsync(httpContext);
        }
    }
}

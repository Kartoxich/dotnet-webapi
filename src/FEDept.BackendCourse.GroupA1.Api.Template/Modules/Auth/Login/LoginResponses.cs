using System.Diagnostics;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;

public static class LoginResponses
{
    public static IResult From(LoginResult result, HttpResponse response) => result switch
    {
        LoginResult.Success success => SignedIn(success, response),

        LoginResult.InvalidRequest invalid
            => TypedResults.ValidationProblem(invalid.Errors.ToDictionary()),

        LoginResult.InvalidCredentials => AuthProblem.Response(
            AuthErrorTypes.InvalidCredentials,
            "Invalid email or password",
            StatusCodes.Status401Unauthorized),

        LoginResult.Unavailable => AuthProblems.ServiceUnavailable(),

        LoginResult.ConfirmationRequired required
            => Results.Accepted(value: ConfirmationTicketResponses.From(required.Ticket)),

        LoginResult.Throttled throttled => AuthProblem.Response(
            AuthErrorTypes.LoginRateLimit,
            "Sign-in confirmation requested too often",
            StatusCodes.Status429TooManyRequests,
            new Dictionary<string, string>
            {
                ["Retry-After"] = ((int)Math.Ceiling(throttled.RetryAfter.TotalSeconds)).ToString(),
            }),

        LoginResult.MailFailed failed => Results.Json(
            ConfirmationTicketResponses.From(failed.Ticket),
            statusCode: StatusCodes.Status503ServiceUnavailable),

        _ => throw new UnreachableException(),
    };

    private static IResult SignedIn(LoginResult.Success success, HttpResponse response)
    {
        AuthCookies.Append(response, success.Tokens);
        return Results.NoContent();
    }
}

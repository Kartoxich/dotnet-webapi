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

        _ => throw new UnreachableException(),
    };

    private static IResult SignedIn(LoginResult.Success success, HttpResponse response)
    {
        AuthCookies.Append(response, success.Tokens);
        return Results.NoContent();
    }
}

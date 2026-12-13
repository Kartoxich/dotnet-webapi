using System.Diagnostics;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login.Confirm;

public static class LoginConfirmResponses
{
    public static IResult From(LoginConfirmResult result, HttpResponse response) => result switch
    {
        LoginConfirmResult.Success success => SignedIn(success, response),

        LoginConfirmResult.InvalidRequest invalid
            => TypedResults.ValidationProblem(invalid.Errors.ToDictionary()),

        LoginConfirmResult.InvalidCode => ConfirmError.InvalidCode(),

        LoginConfirmResult.AttemptsExhausted => ConfirmError.AttemptsExhausted(),

        LoginConfirmResult.InvalidCredentials => AuthProblems.InvalidCredentials(),

        LoginConfirmResult.Unavailable => AuthProblems.ServiceUnavailable(),

        _ => throw new UnreachableException(),
    };

    private static IResult SignedIn(LoginConfirmResult.Success success, HttpResponse response)
    {
        AuthCookies.Append(response, success.Tokens);
        return Results.NoContent();
    }
}

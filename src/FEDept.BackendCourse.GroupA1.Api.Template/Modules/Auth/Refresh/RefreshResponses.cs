using System.Diagnostics;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Refresh;

public static class RefreshResponses
{
    public static IResult From(RefreshResult result, HttpResponse response) => result switch
    {
        RefreshResult.Success success => Refreshed(success, response),
        RefreshResult.InvalidSession => AuthProblems.InvalidSession(),
        RefreshResult.Unavailable => AuthProblems.ServiceUnavailable(),

        _ => throw new UnreachableException(),
    };

    private static IResult Refreshed(RefreshResult.Success success, HttpResponse response)
    {
        AuthCookies.Append(response, success.Tokens);
        return Results.NoContent();
    }
}

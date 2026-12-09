namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Logout;

public static class LogoutResponses
{
    public static IResult From(HttpResponse response)
    {
        AuthCookies.Clear(response);
        return Results.NoContent();
    }
}

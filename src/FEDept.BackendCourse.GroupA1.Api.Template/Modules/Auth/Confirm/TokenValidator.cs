namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

public static class TokenValidator
{
    public static string? Validate(string? token) =>
        token is null || token.Length == 0 ? "Token is required" : null;
}

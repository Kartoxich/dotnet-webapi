namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;

public static class LoginToken
{
    private const char Separator = '.';

    public static string Format(Guid attemptId, string secret) => $"{attemptId}{Separator}{secret}";

    public static bool TryParse(string? token, out Guid attemptId, out string secret)
    {
        attemptId = Guid.Empty;
        secret = string.Empty;

        int at = token?.IndexOf(Separator) ?? -1;
        if (at <= 0 || !Guid.TryParse(token![..at], out attemptId) || attemptId == Guid.Empty)
        {
            return false;
        }

        secret = token[(at + 1)..];
        return secret.Length > 0;
    }
}

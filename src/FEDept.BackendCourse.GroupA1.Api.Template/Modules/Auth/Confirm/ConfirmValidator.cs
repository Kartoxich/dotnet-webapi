namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

public static class ConfirmValidator
{
    public static IReadOnlyDictionary<string, string[]> Validate(
        Guid? attemptId, string? code, string? token) =>
        token is not null
            ? ValidateToken(token)
            : ValidateCode(attemptId, code);

    public static bool IsCodeRequest(Guid? attemptId, string? token) =>
        token is null && attemptId is not null && attemptId != Guid.Empty;

    private static IReadOnlyDictionary<string, string[]> ValidateCode(Guid? attemptId, string? code)
    {
        var errors = new Dictionary<string, string[]>();

        var attemptIdError = AttemptIdValidator.Validate(attemptId);
        var codeError = CodeValidator.Validate(code);

        if (attemptIdError is not null)
        {
            errors["attemptId"] = [attemptIdError];
        }

        if (codeError is not null)
        {
            errors["code"] = [codeError];
        }

        return errors;
    }

    private static IReadOnlyDictionary<string, string[]> ValidateToken(string token)
    {
        var errors = new Dictionary<string, string[]>();

        var tokenError = TokenValidator.Validate(token);

        if (tokenError is not null)
        {
            errors["token"] = [tokenError];
        }

        return errors;
    }
}

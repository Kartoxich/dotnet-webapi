using System.Diagnostics.CodeAnalysis;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login.Confirm;

public static class LoginConfirmValidator
{
    public static bool TryValidate(
        LoginConfirmRequest request,
        [NotNullWhen(true)] out LoginConfirmInput? input,
        out IReadOnlyDictionary<string, string[]> errors)
    {
        input = null;

        if (request.Token is not null && (request.AttemptId is not null || request.Code is not null))
        {
            errors = new Dictionary<string, string[]>
            {
                ["token"] = ["Send either token, or attemptId with code, not both"]
            };
            return false;
        }

        return request.Token is not null
            ? TryValidateToken(request.Token, out input, out errors)
            : TryValidateCode(request.AttemptId, request.Code, out input, out errors);
    }

    private static bool TryValidateCode(
        Guid? attemptId,
        string? code,
        out LoginConfirmInput? input,
        out IReadOnlyDictionary<string, string[]> errors)
    {
        var found = new Dictionary<string, string[]>();

        var attemptIdError = AttemptIdValidator.Validate(attemptId);
        if (attemptIdError is not null)
        {
            found["attemptId"] = [attemptIdError];
        }

        var codeError = CodeValidator.Validate(code);
        if (codeError is not null)
        {
            found["code"] = [codeError];
        }

        errors = found;
        input = found.Count == 0 ? new LoginConfirmInput.Otp(attemptId!.Value, code!) : null;
        return input is not null;
    }

    private static bool TryValidateToken(
        string token,
        out LoginConfirmInput? input,
        out IReadOnlyDictionary<string, string[]> errors)
    {
        input = null;

        if (LoginToken.TryParse(token, out var attemptId, out var encodedSecret)
            && ConfirmationToken.Decode(encodedSecret) is { Length: ConfirmationToken.ByteCount } secret)
        {
            input = new LoginConfirmInput.MagicLink(attemptId, secret);
            errors = new Dictionary<string, string[]>();
            return true;
        }

        errors = new Dictionary<string, string[]> { ["token"] = ["Token is invalid"] };
        return false;
    }
}

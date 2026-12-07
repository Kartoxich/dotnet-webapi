using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;

public static class LoginValidator
{
    private const int MaxPasswordChars = 1024;

    public static IReadOnlyDictionary<string, string[]> Validate(string? email, string? password)
    {
        var errors = new Dictionary<string, string[]>();

        var emailError = EmailValidator.Validate(email);
        if (emailError is not null)
        {
            errors["email"] = [emailError];
        }

        var passwordError = ValidatePassword(password);
        if (passwordError is not null)
        {
            errors["password"] = [passwordError];
        }

        return errors;
    }

    private static string? ValidatePassword(string? password)
    {
        if (string.IsNullOrEmpty(password)) return "Password is required";
        if (password.Length > MaxPasswordChars) return "Password is too long";

        return null;
    }
}

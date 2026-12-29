using System.Text.RegularExpressions;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;

public static partial class EmailValidator
{
    private const int MaxLength = 254;
    private const string Part = @"[^@\s.()<>\[\]:;,\\""]+";
    private const string EmailPattern = "^" + Part + @"(\." + Part + ")*@" + Part + @"(\." + Part + @")+\z";

    [GeneratedRegex(EmailPattern, RegexOptions.CultureInvariant)]
    private static partial Regex EmailRegex();

    public static string? Validate(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return "Email is required";
        }

        return email.Length > MaxLength || email.Any(char.IsControl) || !EmailRegex().IsMatch(email)
            ? "Email is not valid"
            : null;
    }
}

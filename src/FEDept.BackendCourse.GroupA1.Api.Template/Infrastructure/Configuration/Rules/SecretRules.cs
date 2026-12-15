using System.Text;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Rules;

public static class SecretRules
{
    public const int MinBytes = 32;

    public static bool IsValid(string? secret) =>
        !string.IsNullOrWhiteSpace(secret) && Encoding.UTF8.GetByteCount(secret) >= MinBytes;

    public static bool AllDistinct(params string?[] secrets)
    {
        var present = secrets.Where(s => !string.IsNullOrWhiteSpace(s)).ToArray();
        return present.Distinct(StringComparer.Ordinal).Count() == present.Length;
    }
}

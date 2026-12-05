using System.Text;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration;

public static class SecretRules
{
    public const int MinBytes = 32;

    public static bool IsValid(string? secret) =>
        !string.IsNullOrWhiteSpace(secret) && Encoding.UTF8.GetByteCount(secret) >= MinBytes;

    public static bool AllDistinct(params string?[] secrets) =>
        secrets.Distinct(StringComparer.Ordinal).Count() == secrets.Length;
}

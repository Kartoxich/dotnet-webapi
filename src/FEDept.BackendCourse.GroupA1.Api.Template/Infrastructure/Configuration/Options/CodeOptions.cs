using System.ComponentModel.DataAnnotations;
using System.Text;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Attributes;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;

public sealed class CodeOptions
{
    [Range(1, int.MaxValue, ErrorMessage = "Code:MaxAttempts must be positive")]
    public int MaxAttempts { get; init; }
    [Range(1, int.MaxValue, ErrorMessage = "Code:PerMinute must be positive")]
    public int PerMinute { get; init; }
    [Range(1, int.MaxValue, ErrorMessage = "Code:TtlMinutes must be positive")]
    public int TtlMinutes { get; init; }
    [SecretKey(ErrorMessage = "Code:Key must be at least 32 bytes")]
    public string Key { get; init; } = string.Empty;

    private byte[]? _keyBytes;
    public byte[] KeyBytes => _keyBytes ??= Encoding.UTF8.GetBytes(Key);
}

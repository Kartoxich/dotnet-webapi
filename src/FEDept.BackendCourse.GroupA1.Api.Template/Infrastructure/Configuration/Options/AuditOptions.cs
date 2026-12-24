using System.Text;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;

public sealed class AuditOptions
{
    public const string SectionName = "Audit";

    public string UnknownUserKey { get; init; } = string.Empty;

    private byte[]? _keyBytes;
    public byte[] KeyBytes => _keyBytes ??= Encoding.UTF8.GetBytes(UnknownUserKey);
}

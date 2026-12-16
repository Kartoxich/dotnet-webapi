using System.Text;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;

public sealed class AuditOptions
{
    public const string SectionName = "Audit";

    public required string UnknownUserKey { get; init; }

    private byte[]? _keyBytes;
    public byte[] KeyBytes => _keyBytes ??= Encoding.UTF8.GetBytes(UnknownUserKey);
}

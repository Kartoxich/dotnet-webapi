namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;

public sealed class AuditOptions
{
    public const string SectionName = "Audit";

    public required string UnknownUserKey { get; init; }
}

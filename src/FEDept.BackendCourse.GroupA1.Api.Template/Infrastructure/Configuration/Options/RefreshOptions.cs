namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;

public sealed class RefreshOptions
{
    public const string SectionName = "Refresh";

    public required int PerMinute { get; init; }
}

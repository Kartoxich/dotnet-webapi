using System.ComponentModel.DataAnnotations;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;

public sealed class RefreshOptions
{
    public const string SectionName = "Refresh";

    [Range(1, int.MaxValue, ErrorMessage = "Refresh:PerMinute must be positive")]
    public int PerMinute { get; init; }
}

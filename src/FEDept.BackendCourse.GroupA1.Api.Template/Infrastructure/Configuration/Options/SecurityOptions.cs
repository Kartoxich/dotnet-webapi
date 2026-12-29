using System.ComponentModel.DataAnnotations;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;

public sealed class SecurityOptions
{
    [Range(12, 31, ErrorMessage = "Security:WorkFactor must be between 12 and 31")]
    public int WorkFactor { get; init; } = 12;
}

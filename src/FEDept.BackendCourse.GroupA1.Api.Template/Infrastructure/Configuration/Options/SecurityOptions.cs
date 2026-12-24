using System.ComponentModel.DataAnnotations;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;

public sealed class SecurityOptions
{
    [Range(4, 31, ErrorMessage = "Security:WorkFactor must be between 4 and 31")]
    public int WorkFactor { get; init; } = 12;
}

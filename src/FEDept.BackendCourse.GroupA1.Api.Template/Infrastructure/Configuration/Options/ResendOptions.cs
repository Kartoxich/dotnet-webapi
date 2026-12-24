using System.ComponentModel.DataAnnotations;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;

public sealed class ResendOptions
{
    [Range(1, int.MaxValue, ErrorMessage = "Resend:CooldownSeconds must be positive")]
    public int CooldownSeconds { get; init; }
    [Range(1, int.MaxValue, ErrorMessage = "Resend:PerMinute must be positive")]
    public int PerMinute { get; init; }
}

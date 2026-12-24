using System.ComponentModel.DataAnnotations;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;

public sealed class RegistrationOptions
{
    [Range(1, int.MaxValue, ErrorMessage = "Registration:PerMinute must be positive")]
    public int PerMinute { get; init; }
    /// nullable only to detect a missing key; validated at startup
    [Required(ErrorMessage = "Registration:RequireConfirmation must be set")]
    public bool? RequireConfirmation { get; init; }
    [Required(ErrorMessage = "Registration:Method is required")]
    [AllowedValues("otp", "magic_link", ErrorMessage = "Registration:Method must be one of: otp, magic_link")]
    public string Method { get; init; } = string.Empty;
}

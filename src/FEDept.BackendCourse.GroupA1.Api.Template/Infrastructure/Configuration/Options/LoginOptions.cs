using System.ComponentModel.DataAnnotations;
using System.Text;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;

public sealed class LoginOptions
{
    public const string SectionName = "Login";

    public string ChallengeHmacKey { get; init; } = string.Empty;
    /// nullable only to detect a missing key; validated at startup
    [Required(ErrorMessage = "Login:EmailConfirmationEnabled is required")]
    public bool? EmailConfirmationEnabled { get; init; }
    public string EmailConfirmationMethod { get; init; } = string.Empty;
    public int PerMinute { get; init; }
    public int FailureLimit { get; init; }
    public int FailureWindowMinutes { get; init; }

    private byte[]? _keyBytes;
    public byte[] KeyBytes => _keyBytes ??= Encoding.UTF8.GetBytes(ChallengeHmacKey);
}

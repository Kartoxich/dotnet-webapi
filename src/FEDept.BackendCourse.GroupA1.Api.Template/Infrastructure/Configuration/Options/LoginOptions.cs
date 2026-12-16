using System.Text;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;

public sealed class LoginOptions
{
    public const string SectionName = "Login";

    public required string ChallengeHmacKey { get; init; }
    public required bool EmailConfirmationEnabled { get; init; }
    public required string EmailConfirmationMethod { get; init; }
    public required int PerMinute { get; init; }
    public required int FailureLimit { get; init; }
    public required int FailureWindowMinutes { get; init; }

    private byte[]? _keyBytes;
    public byte[] KeyBytes => _keyBytes ??= Encoding.UTF8.GetBytes(ChallengeHmacKey);
}

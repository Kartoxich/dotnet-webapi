namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration;

public sealed class LoginOptions
{
    public const string SectionName = "Login";

    public required string ChallengeHmacKey { get; init; }
    public required bool EmailConfirmationEnabled { get; init; }
    public required string EmailConfirmationMethod { get; init; }
    public required string FrontendOrigin { get; init; }
    public required int PerMinute { get; init; }
}

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;

/// Values fixed by the specification, shared by registration and login challenges.
public static class ChallengeRules
{
    public const int MaxAttempts = 5;

    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    public static readonly TimeSpan ResendCooldown = TimeSpan.FromSeconds(60);
}

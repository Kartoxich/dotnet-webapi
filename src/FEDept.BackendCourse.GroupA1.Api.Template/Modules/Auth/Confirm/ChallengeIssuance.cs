namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

public sealed record ChallengeIssuance(
    Guid Id,
    ChallengeMethod Method,
    byte[] SecretHash,
    DateTimeOffset ExpiresAt,
    DateTimeOffset Now);

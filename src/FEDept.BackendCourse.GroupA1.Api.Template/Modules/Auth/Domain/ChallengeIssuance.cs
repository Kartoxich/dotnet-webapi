using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;

public sealed record ChallengeIssuance(
    Guid Id,
    ChallengeMethod Method,
    byte[] SecretHash,
    DateTimeOffset ExpiresAt,
    DateTimeOffset IssuedAt);

using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

public sealed record ConfirmationTicket(
    ChallengeMethod Method,
    Guid AttemptId,
    DateTimeOffset ExpiresAt,
    TimeSpan Ttl,
    TimeSpan ResendAfter);

using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

public sealed record ConfirmationMessage(
    string Email,
    ChallengeMethod Method,
    string Secret,
    TimeSpan Ttl)
{
    public ConfirmationTicket Ticket(Guid attemptId, DateTimeOffset expiresAt, TimeSpan resendAfter) =>
        new(Method, attemptId, expiresAt, Ttl, resendAfter);
}

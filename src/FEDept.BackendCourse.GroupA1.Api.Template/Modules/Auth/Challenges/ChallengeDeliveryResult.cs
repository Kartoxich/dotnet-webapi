using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Challenges;

public abstract record ChallengeDeliveryResult
{
    private ChallengeDeliveryResult() { }

    public sealed record Sent(ConfirmationTicket Ticket) : ChallengeDeliveryResult;

    public sealed record Throttled(TimeSpan RetryAfter) : ChallengeDeliveryResult;

    public sealed record MailFailed : ChallengeDeliveryResult;

    public sealed record NotPending : ChallengeDeliveryResult;
}

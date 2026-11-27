using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Resend;

public enum ResendOutcome { Accepted, InvalidRequest, MailFailed, Throttled }

public sealed record ResendResult(
    ResendOutcome Outcome,
    ConfirmationTicket? Ticket = null,
    TimeSpan RetryAfter = default,
    IDictionary<string, string[]>? Errors = null)
{
    public static readonly ResendResult Accepted = new(ResendOutcome.Accepted);

    public static ResendResult Issued(ConfirmationTicket ticket)
        => new(ResendOutcome.Accepted, ticket);

    public static readonly ResendResult MailFailed = new(ResendOutcome.MailFailed);

    public static ResendResult Throttled(TimeSpan retryAfter)
        => new(ResendOutcome.Throttled, RetryAfter: retryAfter);

    public static ResendResult InvalidRequest(IDictionary<string, string[]> e)
        => new(ResendOutcome.InvalidRequest, Errors: e);
}

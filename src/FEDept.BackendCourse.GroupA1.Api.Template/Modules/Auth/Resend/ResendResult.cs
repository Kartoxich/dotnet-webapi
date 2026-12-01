using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Resend;

public abstract record ResendResult
{
    private ResendResult() { }

    public sealed record Accepted(ConfirmationTicket? Ticket) : ResendResult;

    public sealed record Throttled(TimeSpan RetryAfter) : ResendResult;

    public sealed record MailFailed : ResendResult;

    public sealed record InvalidRequest(IReadOnlyDictionary<string, string[]> Errors) : ResendResult;
}

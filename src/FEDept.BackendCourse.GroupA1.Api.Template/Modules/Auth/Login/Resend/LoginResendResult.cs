using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login.Resend;

public abstract record LoginResendResult
{
    private LoginResendResult() { }

    public sealed record Accepted(ConfirmationTicket Ticket) : LoginResendResult;

    public sealed record InvalidRequest(IReadOnlyDictionary<string, string[]> Errors) : LoginResendResult;

    public sealed record InvalidAttempt : LoginResendResult;

    public sealed record AttemptsExhausted : LoginResendResult;

    public sealed record Throttled(TimeSpan RetryAfter) : LoginResendResult;

    public sealed record MailFailed(ConfirmationTicket Ticket) : LoginResendResult;

    public sealed record Unavailable : LoginResendResult;
}

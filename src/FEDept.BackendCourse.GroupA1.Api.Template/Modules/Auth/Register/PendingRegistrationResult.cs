using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;

public abstract record PendingRegistrationResult
{
    private PendingRegistrationResult() { }

    public sealed record Issued(ConfirmationTicket Ticket) : PendingRegistrationResult;

    public sealed record Throttled(TimeSpan RetryAfter) : PendingRegistrationResult;

    public sealed record MailFailed : PendingRegistrationResult;
}

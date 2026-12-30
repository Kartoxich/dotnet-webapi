using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;

public abstract record RegisterResult
{
    private RegisterResult() { }

    public sealed record Created(Guid Id, string Email) : RegisterResult;

    public sealed record Pending(ConfirmationTicket Ticket) : RegisterResult;

    public sealed record EmailTaken : RegisterResult;

    public sealed record MailFailed : RegisterResult;

    public sealed record InvalidRequest(IReadOnlyDictionary<string, string[]> Errors) : RegisterResult;
}

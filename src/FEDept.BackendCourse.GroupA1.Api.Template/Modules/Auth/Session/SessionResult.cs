using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Session;

public abstract record SessionResult
{
    private SessionResult() { }

    public sealed record Valid(Guid UserId) : SessionResult;

    public sealed record Invalid(TokenFailure Reason, Guid? UserId = null) : SessionResult;

    public sealed record Unavailable(Exception Error) : SessionResult;
}

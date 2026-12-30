using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

public abstract record ConfirmCheck
{
    private ConfirmCheck() { }

    public sealed record Rejected(ConfirmResult Result) : ConfirmCheck;

    public sealed record Matched(LockedRegistrationAttempt Locked) : ConfirmCheck;
}

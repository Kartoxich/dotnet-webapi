namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

public abstract record ConfirmResult
{
    private ConfirmResult() { }

    public sealed record Succeeded(Guid Id, string Email) : ConfirmResult;

    public sealed record InvalidCode : ConfirmResult;

    public sealed record AttemptsExhausted : ConfirmResult;

    public sealed record InvalidRequest(IReadOnlyDictionary<string, string[]> Errors) : ConfirmResult;
}

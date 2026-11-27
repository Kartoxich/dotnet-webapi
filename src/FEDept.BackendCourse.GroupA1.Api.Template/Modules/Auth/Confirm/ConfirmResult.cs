namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

public enum ConfirmOutcome
{
    Success,
    InvalidRequest,
    InvalidCode,
    AttemptsExhausted,
}

public sealed record ConfirmResult(
    ConfirmOutcome Outcome,
    Guid? Id = null,
    string? Email = null,
    IDictionary<string, string[]>? Errors = null)
{
    public static ConfirmResult Success(Guid id, string email)
        => new(ConfirmOutcome.Success, id, email);

    public static readonly ConfirmResult InvalidCode = new(ConfirmOutcome.InvalidCode);
    public static readonly ConfirmResult AttemptsExhausted = new(ConfirmOutcome.AttemptsExhausted);
    public static ConfirmResult InvalidRequest(IDictionary<string, string[]> e)
        => new(ConfirmOutcome.InvalidRequest, Errors: e);
}

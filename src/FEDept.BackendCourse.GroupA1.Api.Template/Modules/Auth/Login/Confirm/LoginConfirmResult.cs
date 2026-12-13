using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login.Confirm;

public abstract record LoginConfirmResult
{
    private LoginConfirmResult() { }

    public sealed record Success(TokenPair Tokens) : LoginConfirmResult;

    public sealed record InvalidRequest(IReadOnlyDictionary<string, string[]> Errors) : LoginConfirmResult;

    public sealed record InvalidCode : LoginConfirmResult;

    public sealed record AttemptsExhausted : LoginConfirmResult;

    public sealed record InvalidCredentials : LoginConfirmResult;

    public sealed record Unavailable : LoginConfirmResult;
}

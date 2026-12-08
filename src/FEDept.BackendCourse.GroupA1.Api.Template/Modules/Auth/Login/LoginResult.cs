using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;

public abstract record LoginResult
{
    private LoginResult() { }

    public sealed record Success(TokenPair Tokens) : LoginResult;

    public sealed record InvalidRequest(IReadOnlyDictionary<string, string[]> Errors) : LoginResult;

    public sealed record InvalidCredentials() : LoginResult;

    public sealed record Unavailable() : LoginResult;
}

using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Refresh;

public abstract record RefreshResult
{
    private RefreshResult() { }

    public sealed record Success(TokenPair Tokens) : RefreshResult;

    public sealed record InvalidSession() : RefreshResult;

    public sealed record Unavailable() : RefreshResult;
}

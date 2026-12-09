namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

public abstract record TokenIssueResult
{
    private TokenIssueResult() { }

    public sealed record Issued(TokenPair Tokens) : TokenIssueResult;

    public sealed record Failed(Exception Error) : TokenIssueResult;
}

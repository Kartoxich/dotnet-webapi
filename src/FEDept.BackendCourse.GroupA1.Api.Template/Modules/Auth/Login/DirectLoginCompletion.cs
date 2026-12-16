using System.Diagnostics;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;

public sealed class DirectLoginCompletion(
    ITokenPairIssuer tokens,
    IAuthAudit audit) : ILoginCompletion
{
    public Task<LoginResult> CompleteAsync(Guid userId, CancellationToken ct)
    {
        switch (tokens.Issue(userId))
        {
            case TokenIssueResult.Issued issued:
                audit.Write(LogLevel.Information, AuthAuditEvents.LoginSucceeded, new AuditFields(UserId: userId));
                return Task.FromResult<LoginResult>(new LoginResult.Success(issued.Tokens));

            case TokenIssueResult.Failed failed:
                audit.Write(LogLevel.Error, AuthAuditEvents.LoginUnavailable, new AuditFields(UserId: userId), failed.Error);
                return Task.FromResult<LoginResult>(new LoginResult.Unavailable());

            default:
                throw new UnreachableException();
        }
    }
}

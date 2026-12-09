using System.Diagnostics;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;

public sealed class DirectLoginCompletion(
    ITokenPairIssuer tokens,
    ILogger<DirectLoginCompletion> logger) : ILoginCompletion
{
    public Task<LoginResult> CompleteAsync(Guid userId, CancellationToken ct)
    {
        switch (tokens.Issue(userId))
        {
            case TokenIssueResult.Issued issued:
                logger.LogInformation("{Event}: {UserId}", AuthAuditEvents.LoginSucceeded, userId);
                return Task.FromResult<LoginResult>(new LoginResult.Success(issued.Tokens));

            case TokenIssueResult.Failed failed:
                logger.LogError(failed.Error, "{Event}", AuthAuditEvents.LoginUnavailable);
                return Task.FromResult<LoginResult>(new LoginResult.Unavailable());

            default:
                throw new UnreachableException();
        }
    }
}

using System.Diagnostics;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Session;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Refresh;

public sealed class RefreshHandler(
    SessionVerifier session,
    ITokenPairIssuer issuer,
    ILogger<RefreshHandler> logger)
{
    public async Task<RefreshResult> RefreshAsync(string? refreshToken, CancellationToken ct)
    {
        SessionResult verified = await session.VerifyRefreshAsync(refreshToken, ct);

        switch (verified)
        {
            case SessionResult.Invalid invalid:
                logger.LogWarning("{Event}: {Reason}", AuthAuditEvents.RefreshRejected, invalid.Reason);
                return new RefreshResult.InvalidSession();

            case SessionResult.Unavailable unavailable:
                return Unavailable(unavailable.Error);

            case SessionResult.Valid valid:
                return Issue(valid.UserId);

            default:
                throw new InvalidOperationException($"Unhandled session result {verified.GetType().Name}");
        }
    }

    private RefreshResult Issue(Guid userId)
    {
        switch (issuer.Issue(userId))
        {
            case TokenIssueResult.Issued issued:
                logger.LogInformation("{Event}: {UserId}", AuthAuditEvents.RefreshSucceeded, userId);
                return new RefreshResult.Success(issued.Tokens);

            case TokenIssueResult.Failed failed:
                return Unavailable(failed.Error);

            default:
                throw new UnreachableException();
        }
    }

    private RefreshResult Unavailable(Exception error)
    {
        logger.LogError(error, "{Event}", AuthAuditEvents.RefreshUnavailable);
        return new RefreshResult.Unavailable();
    }
}

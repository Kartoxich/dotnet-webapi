using System.Diagnostics;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Session;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Refresh;

public sealed class RefreshHandler(
    SessionVerifier session,
    ITokenPairIssuer issuer,
    IAuthAudit audit)
{
    public async Task<RefreshResult> RefreshAsync(string? refreshToken, CancellationToken ct)
    {
        SessionResult verified = await session.VerifyRefreshAsync(refreshToken, ct);

        switch (verified)
        {
            case SessionResult.Invalid invalid:
                audit.Write(LogLevel.Warning, AuthAuditEvents.RefreshRejected, new AuditFields(
                    UserId: invalid.UserId is { } id ? id : default(AuditUserId?), Reason: invalid.Reason.ToAuditReason()));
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
                audit.Write(LogLevel.Information, AuthAuditEvents.RefreshSucceeded, new AuditFields(UserId: userId));
                return new RefreshResult.Success(issued.Tokens);

            case TokenIssueResult.Failed failed:
                return Unavailable(failed.Error);

            default:
                throw new UnreachableException();
        }
    }

    private RefreshResult Unavailable(Exception error)
    {
        audit.Write(LogLevel.Error, AuthAuditEvents.RefreshUnavailable, exception: error);
        return new RefreshResult.Unavailable();
    }
}

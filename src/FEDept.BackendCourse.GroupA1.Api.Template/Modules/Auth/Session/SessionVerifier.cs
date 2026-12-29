using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Session;

public sealed class SessionVerifier(IJwtService jwt, IUserStatusRepository users)
{
    public Task<SessionResult> VerifyAccessAsync(string? token, CancellationToken ct) =>
        VerifyAsync(jwt.ValidateAccess(token), ct);

    public Task<SessionResult> VerifyRefreshAsync(string? token, CancellationToken ct) =>
        VerifyAsync(jwt.ValidateRefresh(token), ct);

    private async Task<SessionResult> VerifyAsync(JwtCheckResult check, CancellationToken ct)
    {
        if (!check.IsValid)
        {
            return new SessionResult.Invalid(check.Failure!.Value);
        }

        Guid userId = check.UserId!.Value;

        UserStatus? status;
        try
        {
            status = await users.FindStatusByIdAsync(userId, ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return new SessionResult.Unavailable(e);
        }

        return status == UserStatus.Active
            ? new SessionResult.Valid(userId)
            : new SessionResult.Invalid(TokenFailure.UserInactive, status is null ? null : userId);
    }
}

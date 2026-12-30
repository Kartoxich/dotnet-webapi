using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Persistence;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;
using Microsoft.EntityFrameworkCore;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Repositories;

public sealed class LoginChallengeRepository(AppDbContext db) : ILoginChallenges
{
    // The newest attempt delays the next email while it is unfinished or after it ran out of tries.
    // Otherwise five wrong codes would be a way to skip the pause.
    public async Task<LiveLoginAttempt?> FindPausingAsync(Guid userId, CancellationToken ct)
    {
        var newest = await db.LoginChallenges
            .AsNoTracking()
            .Where(c => c.UserId == userId)
            .OrderByDescending(c => c.LastSentAt)
            .Select(c => new { c.Id, c.Method, c.LastSentAt, c.ConsumedReason })
            .FirstOrDefaultAsync(ct);

        return newest is { ConsumedReason: null or LoginChallengeConsumedReason.AttemptsExhausted }
            ? new LiveLoginAttempt(newest.Id, newest.Method, newest.LastSentAt)
            : null;
    }

    public async Task<LockedLogin?> LockForLoginAsync(Guid userId, CancellationToken ct)
    {
        LockedUser? user = await db.LockUserAsync(userId, ct);
        if (user is null)
        {
            return null;
        }

        LoginChallenge? live = await db.LoginChallenges
            .FromSqlInterpolated($"""
                SELECT id, user_id, secret_hash, method, attempts, created_at, last_sent_at,
                       consumed_at, consumed_reason, xmin
                FROM login_challenges
                WHERE user_id = {userId} AND consumed_at IS NULL
                FOR UPDATE
                """)
            .AsTracking()
            .SingleOrDefaultAsync(ct);

        return new LockedLogin(user, live);
    }

    public async Task<LockedAttempt?> LockAttemptAsync(Guid attemptId, CancellationToken ct)
    {
        Guid? userId = await db.LoginChallenges
            .AsNoTracking()
            .Where(c => c.Id == attemptId)
            .Select(c => (Guid?)c.UserId)
            .SingleOrDefaultAsync(ct);

        if (userId is null)
        {
            return null;
        }

        LockedUser? user = await db.LockUserAsync(userId.Value, ct);
        if (user is null)
        {
            return null;
        }

        LoginChallenge? attempt = await db.LoginChallenges
            .FromSqlInterpolated($"""
                SELECT id, user_id, secret_hash, method, attempts, created_at, last_sent_at,
                       consumed_at, consumed_reason, xmin
                FROM login_challenges
                WHERE id = {attemptId}
                FOR UPDATE
                """)
            .AsTracking()
            .SingleOrDefaultAsync(ct);

        return attempt is null ? null : new LockedAttempt(user, attempt);
    }

    public void Add(LoginChallenge challenge) => db.LoginChallenges.Add(challenge);
}

using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Persistence;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using Microsoft.EntityFrameworkCore;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Repositories;

public sealed class ChallengeRepository(AppDbContext db) : IRegistrationChallenges
{
    public async Task<LockedRegistration?> LockForUserAsync(Guid userId, CancellationToken ct)
    {
        LockedUser? user = await db.LockUserAsync(userId, ct);
        if (user is null)
        {
            return null;
        }

        RegistrationChallenge? latest = await db.RegistrationChallenges
            .FromSqlInterpolated($"""
                SELECT id, user_id, secret_hash, method, attempts, expires_at, last_sent_at, consumed_at
                FROM registration_challenges
                WHERE user_id = {userId}
                ORDER BY last_sent_at DESC
                LIMIT 1
                FOR UPDATE
                """)
            .AsTracking()
            .SingleOrDefaultAsync(ct);

        return new LockedRegistration(user, latest);
    }

    public async Task<LockedRegistrationAttempt?> LockAttemptAsync(Guid attemptId, CancellationToken ct)
    {
        Guid? userId = await db.RegistrationChallenges
            .AsNoTracking()
            .Where(c => c.Id == attemptId)
            .Select(c => (Guid?)c.UserId)
            .SingleOrDefaultAsync(ct);

        if (userId is null || await db.LockUserAsync(userId.Value, ct) is not { } user)
        {
            return null;
        }

        RegistrationChallenge? attempt = await db.RegistrationChallenges
            .FromSqlInterpolated($"""
                SELECT id, user_id, secret_hash, method, attempts, expires_at, last_sent_at, consumed_at
                FROM registration_challenges
                WHERE id = {attemptId}
                FOR UPDATE
                """)
            .AsTracking()
            .SingleOrDefaultAsync(ct);

        return attempt is null ? null : new LockedRegistrationAttempt(user, attempt);
    }

    public async Task<LockedRegistrationAttempt?> LockMagicLinkAsync(byte[] secretHash, CancellationToken ct)
    {
        Guid? attemptId = await db.RegistrationChallenges
            .AsNoTracking()
            .Where(c => c.SecretHash == secretHash && c.Method == ChallengeMethod.MagicLink)
            .Select(c => (Guid?)c.Id)
            .SingleOrDefaultAsync(ct);

        if (attemptId is null)
        {
            return null;
        }

        LockedRegistrationAttempt? locked = await LockAttemptAsync(attemptId.Value, ct);

        return locked is not null && locked.Attempt.SecretHash.AsSpan().SequenceEqual(secretHash)
            ? locked
            : null;
    }

    public void Add(RegistrationChallenge challenge) => db.RegistrationChallenges.Add(challenge);
}

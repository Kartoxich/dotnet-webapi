using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Persistence;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;
using Microsoft.EntityFrameworkCore;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Repositories;

public sealed class ChallengeRepository(AppDbContext db) : IChallengeIssuer, IChallengeAttempts
{
    public async Task<IssuedChallenge> IssueAsync(
        Guid userId, ChallengeIssuance challenge, TimeSpan cooldown, CancellationToken ct)
    {
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM users WHERE id = {userId} FOR UPDATE", ct);

        if (!await db.Users.AnyAsync(u => u.Id == userId && u.Status == UserStatus.Pending, ct))
        {
            return new IssuedChallenge(CodeIssue.NotPending, Guid.Empty);
        }

        await db.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM registration_challenges WHERE user_id = {userId} FOR UPDATE", ct);

        RegistrationChallenge? latest = await db.RegistrationChallenges
            .Where(c => c.UserId == userId)
            .OrderByDescending(c => c.LastSentAt)
            .FirstOrDefaultAsync(ct);

        if (latest is not null && latest.LastSentAt > challenge.IssuedAt - cooldown)
        {
            return new IssuedChallenge(
                CodeIssue.Throttled, latest.Id, latest.LastSentAt + cooldown - challenge.IssuedAt);
        }

        RegistrationChallenge? live = latest is { ConsumedAt: null } ? latest : null;

        if (live is null)
        {
            Add(userId, challenge);
            return new IssuedChallenge(CodeIssue.Issued, challenge.Id);
        }

        live.LastSentAt = challenge.IssuedAt;
        live.SecretHash = challenge.SecretHash;
        live.Method = challenge.Method;
        live.ExpiresAt = challenge.ExpiresAt;
        live.Attempts = 0;

        return new IssuedChallenge(CodeIssue.Issued, live.Id);
    }

    private void Add(Guid userId, ChallengeIssuance challenge)
    {
        db.RegistrationChallenges.Add(new RegistrationChallenge
        {
            Id = challenge.Id,
            UserId = userId,
            SecretHash = challenge.SecretHash,
            Method = challenge.Method,
            ExpiresAt = challenge.ExpiresAt,
            Attempts = 0,
            LastSentAt = challenge.IssuedAt,
        });
    }

    public async Task<AttemptInfo?> FindForCodeAsync(Guid attemptId, int maxAttempts, CancellationToken ct)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;

        await db.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM registration_challenges WHERE id = {attemptId} FOR UPDATE", ct);

        return await db.RegistrationChallenges.AsNoTracking()
            .Where(c => c.Id == attemptId && c.Method == ChallengeMethod.Otp
                        && (c.Attempts >= maxAttempts || (c.ConsumedAt == null && c.ExpiresAt > now)))
            .Select(c => new AttemptInfo(c.Id, c.UserId, c.SecretHash, c.Attempts))
            .FirstOrDefaultAsync(ct);
    }

    public async Task<AttemptInfo?> FindLiveBySecretHashAsync(byte[] secretHash, CancellationToken ct)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;

        return await db.RegistrationChallenges.AsNoTracking()
            .Where(c => c.SecretHash == secretHash && c.Method == ChallengeMethod.MagicLink && c.ConsumedAt == null && c.ExpiresAt > now)
            .Select(c => new AttemptInfo(c.Id, c.UserId, c.SecretHash, c.Attempts))
            .FirstOrDefaultAsync(ct);
    }

    public async Task<bool> RegisterWrongAttemptAsync(
        Guid attemptId, byte[] secretHash, int maxAttempts, CancellationToken ct)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;

        var rows = await db.RegistrationChallenges
            .Where(c => c.Id == attemptId && c.SecretHash == secretHash && c.ConsumedAt == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(c => c.Attempts, c => c.Attempts + 1)
                .SetProperty(c => c.ConsumedAt,
                    c => c.Attempts + 1 >= maxAttempts ? now : c.ConsumedAt), ct);

        return rows > 0;
    }

    public async Task<bool> TryMarkConsumedAsync(Guid attemptId, byte[] secretHash, CancellationToken ct)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;

        var rows = await db.RegistrationChallenges
            .Where(c => c.Id == attemptId && c.SecretHash == secretHash
                        && c.ConsumedAt == null && c.ExpiresAt > now)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.ConsumedAt, now), ct);

        return rows > 0;
    }
}

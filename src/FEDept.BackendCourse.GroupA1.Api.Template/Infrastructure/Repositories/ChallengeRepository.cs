using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Persistence;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using Microsoft.EntityFrameworkCore;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Repositories;

public sealed class ChallengeRepository(AppDbContext db) : IChallengeRepository
{
    public async Task<IssuedChallenge> IssueAsync(
        Guid userId, ChallengeIssuance challenge, TimeSpan cooldown, CancellationToken ct)
    {
        RegistrationChallenge? live = await db.RegistrationChallenges
            .SingleOrDefaultAsync(c => c.UserId == userId && c.ConsumedAt == null, ct);

        if (live is null)
        {
            await AddAsync(userId, challenge, ct);
            return new IssuedChallenge(CodeIssue.Issued, challenge.Id);
        }

        if (live.LastSentAt > challenge.Now - cooldown)
        {
            return new IssuedChallenge(CodeIssue.Throttled, live.Id);
        }

        live.LastSentAt = challenge.Now;
        live.SecretHash = challenge.SecretHash;
        live.Method = challenge.Method;
        live.ExpiresAt = challenge.ExpiresAt;
        live.Attempts = 0;

        return new IssuedChallenge(CodeIssue.Issued, live.Id);
    }

    public Task AddAsync(Guid userId, ChallengeIssuance challenge, CancellationToken ct)
    {
        db.RegistrationChallenges.Add(new RegistrationChallenge
        {
            Id = challenge.Id,
            UserId = userId,
            SecretHash = challenge.SecretHash,
            Method = challenge.Method,
            ExpiresAt = challenge.ExpiresAt,
            Attempts = 0,
            LastSentAt = challenge.Now,
        });

        return Task.CompletedTask;
    }

    public async Task<AttemptInfo?> FindLiveAsync(Guid attemptId, CancellationToken ct)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;

        return await db.RegistrationChallenges.AsNoTracking()
            .Where(c => c.Id == attemptId && c.ConsumedAt == null && c.ExpiresAt > now)
            .Select(c => new AttemptInfo(c.Id, c.UserId, c.SecretHash, c.Attempts))
            .FirstOrDefaultAsync(ct);
    }

    public async Task<AttemptInfo?> FindLiveBySecretHashAsync(byte[] secretHash, CancellationToken ct)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;

        return await db.RegistrationChallenges.AsNoTracking()
            .Where(c => c.SecretHash == secretHash && c.ConsumedAt == null && c.ExpiresAt > now)
            .Select(c => new AttemptInfo(c.Id, c.UserId, c.SecretHash, c.Attempts))
            .FirstOrDefaultAsync(ct);
    }

    public async Task<bool> RegisterWrongAttemptAsync(
        Guid attemptId, int maxAttempts, CancellationToken ct)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;

        var rows = await db.RegistrationChallenges
            .Where(c => c.Id == attemptId && c.ConsumedAt == null && c.ExpiresAt > now)
            .ExecuteUpdateAsync(s => s
                .SetProperty(c => c.Attempts, c => c.Attempts + 1)
                .SetProperty(c => c.ConsumedAt,
                    c => c.Attempts + 1 >= maxAttempts ? now : c.ConsumedAt), ct);

        return rows > 0;
    }

    public async Task<bool> TryMarkConsumedAsync(Guid attemptId, CancellationToken ct)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;

        var rows = await db.RegistrationChallenges
            .Where(c => c.Id == attemptId && c.ConsumedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.ConsumedAt, now), ct);

        return rows > 0;
    }
}

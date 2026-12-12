using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;

public class LoginChallenge
{
    private LoginChallenge() { }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public byte[] SecretHash { get; private set; } = [];
    public ChallengeMethod Method { get; private set; }
    public int Attempts { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset LastSentAt { get; private set; }
    public DateTimeOffset? ConsumedAt { get; private set; }
    public LoginChallengeConsumedReason? ConsumedReason { get; private set; }

    public uint Version { get; private set; }

    public bool IsLive => ConsumedAt is null;

    public static LoginChallenge Start(Guid userId, ChallengeIssuance issuance) => new()
    {
        Id = issuance.Id,
        UserId = userId,
        SecretHash = issuance.SecretHash,
        Method = issuance.Method,
        CreatedAt = issuance.IssuedAt,
        LastSentAt = issuance.IssuedAt,
    };

    public bool IsExpired(DateTimeOffset now, TimeSpan ttl) => LastSentAt + ttl <= now;

    public TimeSpan PauseLeft(DateTimeOffset now, TimeSpan cooldown) => PauseLeft(LastSentAt, now, cooldown);

    public static TimeSpan PauseLeft(DateTimeOffset lastSentAt, DateTimeOffset now, TimeSpan cooldown)
    {
        TimeSpan left = lastSentAt + cooldown - now;
        return left > TimeSpan.Zero ? left : TimeSpan.Zero;
    }

    public void Consume(LoginChallengeConsumedReason reason, DateTimeOffset now)
    {
        EnsureLive();
        ConsumedAt = now;
        ConsumedReason = reason;
    }

    public void Replace(byte[] secretHash, DateTimeOffset now)
    {
        EnsureLive();
        SecretHash = secretHash;
        LastSentAt = now;
        Attempts = 0;
    }

    public bool RegisterWrongEntry(int maxAttempts, DateTimeOffset now)
    {
        EnsureLive();
        Attempts++;
        if (Attempts < maxAttempts)
        {
            return false;
        }

        Consume(LoginChallengeConsumedReason.AttemptsExhausted, now);
        return true;
    }

    private void EnsureLive()
    {
        if (!IsLive)
        {
            throw new InvalidOperationException("Login challenge is already consumed.");
        }
    }
}

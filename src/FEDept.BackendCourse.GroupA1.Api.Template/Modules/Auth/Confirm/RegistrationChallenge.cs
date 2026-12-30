using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

public class RegistrationChallenge
{
    private RegistrationChallenge() { }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public byte[] SecretHash { get; private set; } = [];
    public ChallengeMethod Method { get; private set; }
    public int Attempts { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset LastSentAt { get; private set; }
    public DateTimeOffset? ConsumedAt { get; private set; }

    public bool IsLive => ConsumedAt is null;

    public static RegistrationChallenge Start(Guid userId, ChallengeIssuance issuance) => new()
    {
        Id = issuance.Id,
        UserId = userId,
        SecretHash = issuance.SecretHash,
        Method = issuance.Method,
        ExpiresAt = issuance.ExpiresAt,
        LastSentAt = issuance.IssuedAt,
    };

    public bool IsExpired(DateTimeOffset now) => ExpiresAt <= now;

    public void Replace(ChallengeIssuance issuance)
    {
        EnsureLive();
        SecretHash = issuance.SecretHash;
        Method = issuance.Method;
        ExpiresAt = issuance.ExpiresAt;
        LastSentAt = issuance.IssuedAt;
        Attempts = 0;
    }

    public void Consume(DateTimeOffset now)
    {
        EnsureLive();
        ConsumedAt = now;
    }

    public bool RegisterWrongEntry(int maxAttempts, DateTimeOffset now)
    {
        EnsureLive();
        Attempts++;
        if (Attempts < maxAttempts)
        {
            return false;
        }

        Consume(now);
        return true;
    }

    private void EnsureLive()
    {
        if (!IsLive)
        {
            throw new InvalidOperationException("Registration challenge is already consumed.");
        }
    }
}

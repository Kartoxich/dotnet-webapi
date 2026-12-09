using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;

public static class ConfirmationChallenge
{
    public static (ChallengeIssuance Issuance, string Secret) New(
        ChallengeMethod method,
        byte[] key,
        TimeSpan ttl,
        TimeProvider time)
    {
        DateTimeOffset issuedAt = time.GetUtcNow();

        (string secret, byte[] hash) = method switch
        {
            ChallengeMethod.Otp => ConfirmationCode.New(key),
            ChallengeMethod.MagicLink => IssueToken(key),
            _ => throw new ArgumentOutOfRangeException(nameof(method), method, "Unknown challenge method"),
        };

        var issuance = new ChallengeIssuance(
            Guid.CreateVersion7(),
            method,
            hash,
            issuedAt + ttl,
            issuedAt);

        return (issuance, secret);
    }

    private static (string Secret, byte[] Hash) IssueToken(byte[] key)
    {
        byte[] token = ConfirmationToken.New();
        return (ConfirmationToken.Encode(token), CodeProtector.ProtectBytes(token, key));
    }
}

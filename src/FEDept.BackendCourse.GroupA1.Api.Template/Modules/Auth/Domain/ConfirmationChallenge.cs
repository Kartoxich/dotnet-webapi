using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;

public static class ConfirmationChallenge
{
    public static (ChallengeIssuance Issuance, string Secret, TimeSpan Ttl, TimeSpan ResendAfter) New(
        ChallengeMethod method,
        CodeOptions code,
        ResendOptions resend)
    {
        DateTimeOffset issuedAt = DateTimeOffset.UtcNow;
        DateTimeOffset expiresAt = issuedAt.AddMinutes(code.TtlMinutes);

        (string secret, byte[] hash) = method switch
        {
            ChallengeMethod.Otp => ConfirmationCode.New(code.KeyBytes),
            ChallengeMethod.MagicLink => IssueToken(code.KeyBytes),
            _ => throw new ArgumentOutOfRangeException(nameof(method), method, "Unknown challenge method"),
        };

        var issuance = new ChallengeIssuance(
            Guid.CreateVersion7(),
            method,
            hash,
            expiresAt,
            issuedAt);

        return (
            issuance,
            secret,
            TimeSpan.FromMinutes(code.TtlMinutes),
            TimeSpan.FromSeconds(resend.CooldownSeconds));
    }

    private static (string Secret, byte[] Hash) IssueToken(byte[] key)
    {
        byte[] token = ConfirmationToken.New();
        return (ConfirmationToken.Encode(token), CodeProtector.ProtectBytes(token, key));
    }
}

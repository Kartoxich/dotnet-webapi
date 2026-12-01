using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;

public static class ConfirmationChallenge
{
    public static ChallengeMethod FromConfig(string method) => method switch
    {
        "otp" => ChallengeMethod.Otp,
        "magic_link" => ChallengeMethod.MagicLink,
        _ => throw new ArgumentOutOfRangeException(nameof(method), method, "Unknown challenge method"),
    };

    public static (ChallengeIssuance Issuance, string Secret, TimeSpan Ttl, TimeSpan ResendAfter) New(
        ChallengeMethod method,
        CodeOptions code,
        ResendOptions resend)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        DateTimeOffset expiresAt = now.AddMinutes(code.TtlMinutes);

        (string secret, byte[] hash) = method switch
        {
            ChallengeMethod.Otp => IssueOtp(code.KeyBytes),
            ChallengeMethod.MagicLink => IssueToken(code.KeyBytes),
            _ => throw new ArgumentOutOfRangeException(nameof(method), method, "Unknown challenge method"),
        };

        var issuance = new ChallengeIssuance(
            Guid.CreateVersion7(),
            method,
            hash,
            expiresAt,
            now);

        return (
            issuance,
            secret,
            TimeSpan.FromMinutes(code.TtlMinutes),
            TimeSpan.FromSeconds(resend.CooldownSeconds));
    }

    private static (string Secret, byte[] Hash) IssueOtp(byte[] key)
    {
        var (code, hash) = ConfirmationCode.New(key);
        return (code, hash);
    }

    private static (string Secret, byte[] Hash) IssueToken(byte[] key)
    {
        byte[] token = ConfirmationToken.New();
        return (ConfirmationToken.Encode(token), CodeProtector.ProtectBytes(token, key));
    }
}

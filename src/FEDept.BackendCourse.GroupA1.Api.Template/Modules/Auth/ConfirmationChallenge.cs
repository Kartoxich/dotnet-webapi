using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;

public static class ConfirmationChallenge
{
    public static ChallengeMethod FromConfig(string method) => method switch
    {
        "otp" => ChallengeMethod.Otp,
        "magic_link" => ChallengeMethod.MagicLink,
        _ => throw new ArgumentOutOfRangeException(nameof(method), method, "Unknown challenge method"),
    };

    public static (ConfirmationMessage Message, byte[] Hash) New(
        string email,
        Guid userId,
        ChallengeMethod method,
        CodeOptions code,
        ResendOptions resend)
    {
        DateTimeOffset expiresAt = DateTimeOffset.UtcNow.AddMinutes(code.TtlMinutes);
        var ttl = TimeSpan.FromMinutes(code.TtlMinutes);
        var resendAfter = TimeSpan.FromSeconds(resend.CooldownSeconds);

        (string secret, Guid? attemptId, byte[] hash) = method switch
        {
            ChallengeMethod.Otp => IssueOtp(userId, code.KeyBytes),
            ChallengeMethod.MagicLink => IssueToken(code.KeyBytes),
            _ => throw new ArgumentOutOfRangeException(nameof(method), method, "Unknown challenge method"),
        };

        var message = new ConfirmationMessage(
            email, method, secret, attemptId, expiresAt, ttl, resendAfter);

        return (message, hash);
    }

    private static (string Secret, Guid? AttemptId, byte[] Hash) IssueOtp(Guid userId, byte[] key)
    {
        var (code, hash) = ConfirmationCode.New(key);
        return (code, userId, hash);
    }

    private static (string Secret, Guid? AttemptId, byte[] Hash) IssueToken(byte[] key)
    {
        byte[] token = ConfirmationToken.New();
        return (ConfirmationToken.Encode(token), null, CodeProtector.ProtectBytes(token, key));
    }
}

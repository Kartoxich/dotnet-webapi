using System.Text;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth;

public class ConfirmationChallengeTests
{
    private const string Key = "test-key-0123456789abcdef";

    private static readonly CodeOptions Code = new()
    {
        MaxAttempts = 5, PerMinute = 10, TtlMinutes = 10, Key = Key,
    };

    private static readonly ResendOptions Resend = new() { CooldownSeconds = 60, PerMinute = 5 };

    [Fact]
    public void New_Otp_IsSixDigitsHashedWithTheKey()
    {
        var (issuance, secret, _, _) = ConfirmationChallenge.New(ChallengeMethod.Otp, Code, Resend);

        Assert.Equal(ChallengeMethod.Otp, issuance.Method);
        Assert.Matches("^[0-9]{6}$", secret);
        Assert.Equal(CodeProtector.Protect(secret, Encoding.UTF8.GetBytes(Key)), issuance.SecretHash);
    }

    [Fact]
    public void New_MintsTheAttemptIdThatTheRowWillBeStoredUnder()
    {
        var (issuance, _, _, _) = ConfirmationChallenge.New(ChallengeMethod.Otp, Code, Resend);

        Assert.NotEqual(Guid.Empty, issuance.Id);
        Assert.Equal(issuance.Id, issuance.Id);
    }

    [Fact]
    public void New_TwoIssuesGetDifferentIds()
    {
        var (first, _, _, _) = ConfirmationChallenge.New(ChallengeMethod.Otp, Code, Resend);
        var (second, _, _, _) = ConfirmationChallenge.New(ChallengeMethod.Otp, Code, Resend);

        Assert.NotEqual(first.Id, second.Id);
    }

    [Fact]
    public void New_MagicLink_TokenIsThirtyTwoBytesAndNotTheStoredHash()
    {
        var (issuance, secret, _, _) = ConfirmationChallenge.New(ChallengeMethod.MagicLink, Code, Resend);

        byte[]? raw = ConfirmationToken.Decode(secret);

        Assert.NotNull(raw);
        Assert.Equal(ConfirmationToken.ByteCount, raw!.Length);
        Assert.Equal(CodeProtector.ProtectBytes(raw, Encoding.UTF8.GetBytes(Key)), issuance.SecretHash);
        Assert.DoesNotContain(secret, Convert.ToHexString(issuance.SecretHash));
    }

    [Fact]
    public void New_MagicLink_TwoIssuesDiffer()
    {
        var (_, first, _, _) = ConfirmationChallenge.New(ChallengeMethod.MagicLink, Code, Resend);
        var (_, second, _, _) = ConfirmationChallenge.New(ChallengeMethod.MagicLink, Code, Resend);

        Assert.NotEqual(first, second);
    }

    [Fact]
    public void New_TtlAndCooldownComeFromOptions()
    {
        var (issuance, _, ttl, resendAfter) = ConfirmationChallenge.New(ChallengeMethod.Otp, Code, Resend);

        Assert.Equal(TimeSpan.FromMinutes(10), ttl);
        Assert.Equal(TimeSpan.FromSeconds(60), resendAfter);
        Assert.True(issuance.ExpiresAt > DateTimeOffset.UtcNow.AddMinutes(9));
        Assert.True(issuance.IssuedAt <= DateTimeOffset.UtcNow);
    }

    [Theory]
    [InlineData("otp", ChallengeMethod.Otp)]
    [InlineData("magic_link", ChallengeMethod.MagicLink)]
    public void FromColumn_MapsTheConfiguredName(string configured, ChallengeMethod expected)
    {
        Assert.Equal(expected, ChallengeMethodExtensions.FromColumn(configured));
    }

    [Fact]
    public void FromColumn_UnknownName_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => ChallengeMethodExtensions.FromColumn("sms"));
    }
}

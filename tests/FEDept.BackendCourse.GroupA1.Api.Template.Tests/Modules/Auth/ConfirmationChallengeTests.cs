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
        var (message, hash) = ConfirmationChallenge.New(
            "a@b.c", Guid.NewGuid(), ChallengeMethod.Otp, Code, Resend);

        Assert.Equal(ChallengeMethod.Otp, message.Method);
        Assert.Matches("^[0-9]{6}$", message.Secret);
        Assert.Equal(CodeProtector.Protect(message.Secret, Encoding.UTF8.GetBytes(Key)), hash);
    }

    [Fact]
    public void New_MagicLink_CarriesNoAttemptId()
    {
        var (message, _) = ConfirmationChallenge.New(
            "a@b.c", Guid.NewGuid(), ChallengeMethod.MagicLink, Code, Resend);

        Assert.Equal(ChallengeMethod.MagicLink, message.Method);
        Assert.Null(message.AttemptId);
        Assert.Equal(Guid.Empty, message.Ticket.AttemptId);
    }

    [Fact]
    public void New_MagicLink_TokenIsThirtyTwoBytesAndNotTheStoredHash()
    {
        var (message, hash) = ConfirmationChallenge.New(
            "a@b.c", Guid.NewGuid(), ChallengeMethod.MagicLink, Code, Resend);

        byte[]? raw = ConfirmationToken.Decode(message.Secret);

        Assert.NotNull(raw);
        Assert.Equal(ConfirmationToken.ByteCount, raw!.Length);
        Assert.Equal(CodeProtector.ProtectBytes(raw, Encoding.UTF8.GetBytes(Key)), hash);
        Assert.DoesNotContain(message.Secret, Convert.ToHexString(hash));
    }

    [Fact]
    public void New_MagicLink_TwoIssuesDiffer()
    {
        var (first, _) = ConfirmationChallenge.New(
            "a@b.c", Guid.NewGuid(), ChallengeMethod.MagicLink, Code, Resend);
        var (second, _) = ConfirmationChallenge.New(
            "a@b.c", Guid.NewGuid(), ChallengeMethod.MagicLink, Code, Resend);

        Assert.NotEqual(first.Secret, second.Secret);
    }

    [Fact]
    public void New_TtlAndCooldownComeFromOptions()
    {
        var (message, _) = ConfirmationChallenge.New(
            "a@b.c", Guid.NewGuid(), ChallengeMethod.Otp, Code, Resend);

        Assert.Equal(TimeSpan.FromMinutes(10), message.Ttl);
        Assert.Equal(TimeSpan.FromSeconds(60), message.ResendAfter);
        Assert.True(message.ExpiresAt > DateTimeOffset.UtcNow.AddMinutes(9));
    }

    [Theory]
    [InlineData("otp", ChallengeMethod.Otp)]
    [InlineData("magic_link", ChallengeMethod.MagicLink)]
    public void FromConfig_MapsTheConfiguredName(string configured, ChallengeMethod expected)
    {
        Assert.Equal(expected, ConfirmationChallenge.FromConfig(configured));
    }

    [Fact]
    public void FromConfig_UnknownName_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ConfirmationChallenge.FromConfig("sms"));
    }
}

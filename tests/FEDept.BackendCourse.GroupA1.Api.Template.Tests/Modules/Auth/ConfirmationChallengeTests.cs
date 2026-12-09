using System.Text;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth;

public class ConfirmationChallengeTests
{
    private const string Key = "test-key-0123456789abcdef";

    private static readonly byte[] KeyBytes = Encoding.UTF8.GetBytes(Key);
    private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(10);
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static (ChallengeIssuance Issuance, string Secret) New(ChallengeMethod method) =>
        ConfirmationChallenge.New(method, KeyBytes, Ttl, new FakeTimeProvider(Now));

    [Fact]
    public void New_Otp_IsSixDigitsHashedWithTheKey()
    {
        var (issuance, secret) = New(ChallengeMethod.Otp);

        Assert.Equal(ChallengeMethod.Otp, issuance.Method);
        Assert.Matches("^[0-9]{6}$", secret);
        Assert.Equal(CodeProtector.Protect(secret, Encoding.UTF8.GetBytes(Key)), issuance.SecretHash);
    }

    [Fact]
    public void New_MintsTheAttemptIdThatTheRowWillBeStoredUnder()
    {
        var (issuance, _) = New(ChallengeMethod.Otp);

        Assert.NotEqual(Guid.Empty, issuance.Id);
        Assert.Equal(issuance.Id, issuance.Id);
    }

    [Fact]
    public void New_TwoIssuesGetDifferentIds()
    {
        var (first, _) = New(ChallengeMethod.Otp);
        var (second, _) = New(ChallengeMethod.Otp);

        Assert.NotEqual(first.Id, second.Id);
    }

    [Fact]
    public void New_MagicLink_TokenIsThirtyTwoBytesAndNotTheStoredHash()
    {
        var (issuance, secret) = New(ChallengeMethod.MagicLink);

        byte[]? raw = ConfirmationToken.Decode(secret);

        Assert.NotNull(raw);
        Assert.Equal(ConfirmationToken.ByteCount, raw!.Length);
        Assert.Equal(CodeProtector.ProtectBytes(raw, Encoding.UTF8.GetBytes(Key)), issuance.SecretHash);
        Assert.DoesNotContain(secret, Convert.ToHexString(issuance.SecretHash));
    }

    [Fact]
    public void New_MagicLink_TwoIssuesDiffer()
    {
        var (_, first) = New(ChallengeMethod.MagicLink);
        var (_, second) = New(ChallengeMethod.MagicLink);

        Assert.NotEqual(first, second);
    }

    [Fact]
    public void New_TimestampsComeFromTheClockAndTheTtl()
    {
        var (issuance, _) = New(ChallengeMethod.Otp);

        Assert.Equal(Now, issuance.IssuedAt);
        Assert.Equal(Now + Ttl, issuance.ExpiresAt);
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

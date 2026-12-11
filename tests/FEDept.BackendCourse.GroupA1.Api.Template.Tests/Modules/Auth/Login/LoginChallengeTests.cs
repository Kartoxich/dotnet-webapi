using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Login;

public class LoginChallengeTests
{
    private static readonly DateTimeOffset T0 = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan Cooldown = TimeSpan.FromSeconds(60);

    private static LoginChallenge NewChallenge(ChallengeMethod method = ChallengeMethod.Otp) =>
        LoginChallenge.Start(
            Guid.NewGuid(),
            new ChallengeIssuance(Guid.NewGuid(), method, [1, 2, 3], T0 + Ttl, T0));

    [Fact]
    public void Start_TakesIdMethodHashAndTimesFromTheIssuance()
    {
        Guid userId = Guid.NewGuid();
        var issuance = new ChallengeIssuance(Guid.NewGuid(), ChallengeMethod.MagicLink, [9, 9], T0 + Ttl, T0);

        LoginChallenge c = LoginChallenge.Start(userId, issuance);

        Assert.Equal(issuance.Id, c.Id);
        Assert.Equal(userId, c.UserId);
        Assert.Equal(ChallengeMethod.MagicLink, c.Method);
        Assert.Equal(new byte[] { 9, 9 }, c.SecretHash);
        Assert.Equal(T0, c.CreatedAt);
        Assert.Equal(T0, c.LastSentAt);
        Assert.Equal(0, c.Attempts);
        Assert.True(c.IsLive);
        Assert.Null(c.ConsumedReason);
    }

    [Theory]
    [InlineData(599, false)]
    [InlineData(600, true)]   // expiry is last_sent_at + 10 min, and the boundary itself is expired
    [InlineData(601, true)]
    public void IsExpired_UsesLastSentAtPlusTtl(int secondsSinceSent, bool expected)
        => Assert.Equal(expected, NewChallenge().IsExpired(T0.AddSeconds(secondsSinceSent), Ttl));

    [Fact]
    public void IsExpired_ResendExtendsTheLife()
    {
        LoginChallenge c = NewChallenge();
        c.Replace([4], T0.AddMinutes(9));

        Assert.False(c.IsExpired(T0.AddMinutes(15), Ttl));
        Assert.True(c.IsExpired(T0.AddMinutes(19), Ttl));
    }

    [Theory]
    [InlineData(0, 60)]
    [InlineData(45, 15)]
    [InlineData(60, 0)]
    [InlineData(500, 0)]
    public void PauseLeft_IsRemainingSecondsAndNeverNegative(int secondsSinceSent, int expectedLeft)
        => Assert.Equal(
            TimeSpan.FromSeconds(expectedLeft),
            NewChallenge().PauseLeft(T0.AddSeconds(secondsSinceSent), Cooldown));

    [Fact]
    public void Consume_MarksReasonAndTime()
    {
        LoginChallenge c = NewChallenge();

        c.Consume(LoginChallengeConsumedReason.Confirmed, T0.AddSeconds(5));

        Assert.False(c.IsLive);
        Assert.Equal(LoginChallengeConsumedReason.Confirmed, c.ConsumedReason);
        Assert.Equal(T0.AddSeconds(5), c.ConsumedAt);
    }

    [Fact]
    public void Consume_AlreadyConsumed_Throws()
    {
        LoginChallenge c = NewChallenge();
        c.Consume(LoginChallengeConsumedReason.Replaced, T0);

        Assert.Throws<InvalidOperationException>(() => c.Consume(LoginChallengeConsumedReason.Confirmed, T0));
    }

    [Fact]
    public void Replace_NewHashNewSendTimeAttemptsReset_MethodKept()
    {
        LoginChallenge c = NewChallenge(ChallengeMethod.MagicLink);
        c.RegisterWrongEntry(5, T0);

        c.Replace([7, 7], T0.AddSeconds(70));

        Assert.Equal(new byte[] { 7, 7 }, c.SecretHash);
        Assert.Equal(T0.AddSeconds(70), c.LastSentAt);
        Assert.Equal(0, c.Attempts);
        Assert.Equal(ChallengeMethod.MagicLink, c.Method);
        Assert.True(c.IsLive);
    }

    [Fact]
    public void Replace_Consumed_Throws()
    {
        LoginChallenge c = NewChallenge();
        c.Consume(LoginChallengeConsumedReason.AttemptsExhausted, T0);

        Assert.Throws<InvalidOperationException>(() => c.Replace([1], T0));
    }

    [Fact]
    public void RegisterWrongEntry_BelowTheLimit_OnlyCounts()
    {
        LoginChallenge c = NewChallenge();

        for (int i = 1; i <= 4; i++)
        {
            Assert.False(c.RegisterWrongEntry(5, T0));
            Assert.Equal(i, c.Attempts);
            Assert.True(c.IsLive);
        }
    }

    [Fact]
    public void RegisterWrongEntry_TheFifthWrongEntry_ExhaustsTheChallenge()
    {
        LoginChallenge c = NewChallenge();
        for (int i = 0; i < 4; i++) c.RegisterWrongEntry(5, T0);

        bool exhausted = c.RegisterWrongEntry(5, T0.AddSeconds(3));

        Assert.True(exhausted);
        Assert.Equal(5, c.Attempts);
        Assert.Equal(LoginChallengeConsumedReason.AttemptsExhausted, c.ConsumedReason);
        Assert.Equal(T0.AddSeconds(3), c.ConsumedAt);
    }

    [Fact]
    public void RegisterWrongEntry_AfterExhaustion_Throws()
    {
        LoginChallenge c = NewChallenge();
        for (int i = 0; i < 5; i++) c.RegisterWrongEntry(5, T0);

        Assert.Throws<InvalidOperationException>(() => c.RegisterWrongEntry(5, T0));
    }
}

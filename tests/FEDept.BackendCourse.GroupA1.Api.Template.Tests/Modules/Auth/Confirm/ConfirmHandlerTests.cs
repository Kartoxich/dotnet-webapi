using System.Text;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Confirm;

public class ConfirmHandlerTests
{
    private const string CodeKey = "test-key-0123456789abcdef";
    private const string CorrectCode = "111111";
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly Guid AttemptId = Guid.NewGuid();

    private static readonly byte[] CorrectHash =
        CodeProtector.Protect(CorrectCode, Encoding.UTF8.GetBytes(CodeKey));

    private static RegistrationChallenge Live(
        int attempts, ChallengeMethod method = ChallengeMethod.Otp, byte[]? hash = null, TimeSpan? age = null)
    {
        DateTimeOffset issuedAt = DateTimeOffset.UtcNow - (age ?? TimeSpan.Zero);
        var challenge = RegistrationChallenge.Start(UserId, new ChallengeIssuance(
            AttemptId, method, hash ?? CorrectHash, issuedAt + ChallengeRules.Lifetime, issuedAt));

        for (var i = 0; i < attempts; i++)
        {
            challenge.RegisterWrongEntry(int.MaxValue, issuedAt);
        }

        return challenge;
    }

    private static RegistrationChallenge Consumed()
    {
        RegistrationChallenge challenge = Live(1);
        challenge.Consume(DateTimeOffset.UtcNow);
        return challenge;
    }

    private static readonly IOptions<CodeOptions> Options = Microsoft.Extensions.Options.Options.Create(
        new CodeOptions { PerMinute = 10, Key = CodeKey });

    private static ConfirmHandler Build(FakeUsers u, FakeChallenges c, FakeUnitOfWork w)
    {
        var attemptConfirmation = new AttemptConfirmation(u, w, TimeProvider.System, new CapturingAudit());

        return new ConfirmHandler(
            new CodeConfirmation(c, attemptConfirmation, w, Options, TimeProvider.System, new CapturingAudit()),
            new TokenConfirmation(c, attemptConfirmation, Options, TimeProvider.System, new CapturingAudit()),
            new CapturingAudit());
    }

    [Fact]
    public async Task ConfirmAsync_CorrectCode_ActivatesTheAttemptOwnerAndSavesExactlyOnce()
    {
        var u = new FakeUsers();
        var w = new FakeUnitOfWork();

        var r = await Build(u, new FakeChallenges { Attempt = Live(1) }, w)
            .ConfirmAsync(AttemptId, CorrectCode, null, default);

        Assert.IsType<ConfirmResult.Succeeded>(r);
        Assert.Equal(UserId, u.ActivatedId);
        Assert.Equal(1, w.SaveCount);
    }

    [Fact]
    public async Task ConfirmAsync_CorrectCode_ActivatesAndConsumesInOneTransaction()
    {
        RegistrationChallenge attempt = Live(1);
        var w = new FakeUnitOfWork();

        var r = await Build(new FakeUsers(), new FakeChallenges { Attempt = attempt }, w)
            .ConfirmAsync(AttemptId, CorrectCode, null, default);

        Assert.IsType<ConfirmResult.Succeeded>(r);
        Assert.Equal(1, w.TransactionCount);
        Assert.Equal(1, w.CommittedCount);
        Assert.False(attempt.IsLive);
    }

    [Fact]
    public async Task ConfirmAsync_LostActivation_ConsumesNothingAndSavesNothing()
    {
        var u = new FakeUsers { ActivationResult = false };
        RegistrationChallenge attempt = Live(1);
        var c = new FakeChallenges { Attempt = attempt };
        var w = new FakeUnitOfWork();

        var r = await Build(u, c, w).ConfirmAsync(AttemptId, CorrectCode, null, default);

        Assert.IsType<ConfirmResult.InvalidCode>(r);
        Assert.True(attempt.IsLive);
        Assert.Equal(0, w.SaveCount);
    }

    [Fact]
    public async Task ConfirmAsync_WrongCode_CommitsOnlyTheCheck()
    {
        var w = new FakeUnitOfWork();

        await Build(new FakeUsers(), new FakeChallenges { Attempt = Live(1) }, w)
            .ConfirmAsync(AttemptId, "222222", null, default);

        Assert.Equal(1, w.CommittedCount);
    }

    [Fact]
    public async Task ConfirmAsync_AlreadyConsumed_SavesNothing()
    {
        var w = new FakeUnitOfWork();

        await Build(new FakeUsers(),
                new FakeChallenges { Attempt = Consumed() }, w)
            .ConfirmAsync(AttemptId, CorrectCode, null, default);

        Assert.Equal(0, w.SaveCount);
    }

    [Fact]
    public async Task ConfirmAsync_Success_CarriesTheActivatedUserIdentity()
    {
        var u = new FakeUsers();

        var r = await Build(u, new FakeChallenges { Attempt = Live(1) }, new FakeUnitOfWork())
            .ConfirmAsync(AttemptId, CorrectCode, null, default);

        var succeeded = Assert.IsType<ConfirmResult.Succeeded>(r);
        Assert.Equal(UserId, succeeded.Id);
        Assert.Equal($"{UserId:N}@example.com", succeeded.Email);
    }

    [Fact]
    public async Task ConfirmAsync_ActivationLost_ReturnsInvalidCode_AndSavesNothing()
    {
        var u = new FakeUsers { ActivationResult = false };
        var w = new FakeUnitOfWork();

        var r = await Build(u, new FakeChallenges { Attempt = Live(1) }, w)
            .ConfirmAsync(AttemptId, CorrectCode, null, default);

        Assert.IsType<ConfirmResult.InvalidCode>(r);
        Assert.Equal(0, w.SaveCount);
    }

    [Fact]
    public async Task ConfirmAsync_FindsTheAttemptByIdAndNeverLooksUpByEmail()
    {
        var u = new FakeUsers();
        var c = new FakeChallenges { Attempt = Live(1) };

        await Build(u, c, new FakeUnitOfWork()).ConfirmAsync(AttemptId, CorrectCode, null, default);

        Assert.Equal(AttemptId, c.LastAttemptId);
        Assert.False(u.FindCalled);
    }

    [Fact]
    public async Task ConfirmAsync_WrongCode_SpendsAttemptAndActivatesNothing()
    {
        var u = new FakeUsers();
        var w = new FakeUnitOfWork();

        var r = await Build(u, new FakeChallenges { Attempt = Live(1) }, w)
            .ConfirmAsync(AttemptId, "222222", null, default);

        Assert.IsType<ConfirmResult.InvalidCode>(r);
        Assert.Null(u.ActivatedId);
        Assert.Equal(1, w.SaveCount);
    }

    [Fact]
    public async Task ConfirmAsync_AttemptsExactlyAtLimit_IsLockedOut()
    {
        RegistrationChallenge attempt = Live(5);
        var c = new FakeChallenges { Attempt = attempt };

        var r = await Build(new FakeUsers(), c, new FakeUnitOfWork())
            .ConfirmAsync(AttemptId, CorrectCode, null, default);

        Assert.IsType<ConfirmResult.AttemptsExhausted>(r);
        Assert.True(attempt.IsLive);
    }

    [Fact]
    public async Task ConfirmAsync_WrongCodeAfterLockoutReached_DoesNotChargeAgain()
    {
        RegistrationChallenge attempt = Live(6);
        var c = new FakeChallenges { Attempt = attempt };

        var r = await Build(new FakeUsers(), c, new FakeUnitOfWork())
            .ConfirmAsync(AttemptId, CorrectCode, null, default);

        Assert.IsType<ConfirmResult.AttemptsExhausted>(r);
        Assert.Equal(6, attempt.Attempts);
        Assert.True(attempt.IsLive);
    }

    [Fact]
    public async Task ConfirmAsync_WrongCode_SpendsExactlyOneAttempt()
    {
        RegistrationChallenge attempt = Live(1);
        var c = new FakeChallenges { Attempt = attempt };

        var r = await Build(new FakeUsers(), c, new FakeUnitOfWork())
            .ConfirmAsync(AttemptId, "222222", null, default);

        Assert.IsType<ConfirmResult.InvalidCode>(r);
        Assert.Equal(2, attempt.Attempts);
        Assert.True(attempt.IsLive);
    }

    [Fact]
    public async Task ConfirmAsync_FifthWrongInput_ChargesItAndAnswersWrongCode()
    {
        RegistrationChallenge attempt = Live(4);
        var c = new FakeChallenges { Attempt = attempt };

        var r = await Build(new FakeUsers(), c, new FakeUnitOfWork())
            .ConfirmAsync(AttemptId, "222222", null, default);

        Assert.IsType<ConfirmResult.InvalidCode>(r);
        Assert.Equal(5, attempt.Attempts);
        Assert.False(attempt.IsLive);
    }

    [Fact]
    public async Task ConfirmAsync_ExpiredAttempt_IsInvalidCode_AndSpendsNothing()
    {
        RegistrationChallenge attempt = Live(1, age: ChallengeRules.Lifetime);
        var u = new FakeUsers();

        var r = await Build(u, new FakeChallenges { Attempt = attempt }, new FakeUnitOfWork())
            .ConfirmAsync(AttemptId, CorrectCode, null, default);

        Assert.IsType<ConfirmResult.InvalidCode>(r);
        Assert.Equal(1, attempt.Attempts);
        Assert.Null(u.ActivatedId);
    }

    [Fact]
    public async Task ConfirmAsync_CorrectCode_SpendsNoAttempt()
    {
        RegistrationChallenge attempt = Live(1);
        var c = new FakeChallenges { Attempt = attempt };

        var r = await Build(new FakeUsers(), c, new FakeUnitOfWork())
            .ConfirmAsync(AttemptId, CorrectCode, null, default);

        Assert.IsType<ConfirmResult.Succeeded>(r);
        Assert.Equal(1, attempt.Attempts);
    }

    [Fact]
    public async Task ConfirmAsync_AlreadyConsumed_ReturnsInvalidCode()
    {
        var w = new FakeUnitOfWork();

        var r = await Build(new FakeUsers(),
            new FakeChallenges { Attempt = Consumed() }, w)
            .ConfirmAsync(AttemptId, CorrectCode, null, default);

        Assert.IsType<ConfirmResult.InvalidCode>(r);
        Assert.Equal(0, w.SaveCount);
    }

    [Fact]
    public async Task ConfirmAsync_UnknownAttempt_ReturnsInvalidCode()
    {
        var c = new FakeChallenges { Attempt = null };

        var r = await Build(new FakeUsers(), c, new FakeUnitOfWork())
            .ConfirmAsync(Guid.NewGuid(), CorrectCode, null, default);

        Assert.IsType<ConfirmResult.InvalidCode>(r);
    }

    [Fact]
    public async Task ConfirmAsync_NoLiveChallenge_ReturnsInvalidCode_AndSpendsNothing()
    {
        var c = new FakeChallenges { Attempt = null };

        var r = await Build(new FakeUsers(), c, new FakeUnitOfWork())
            .ConfirmAsync(AttemptId, CorrectCode, null, default);

        Assert.IsType<ConfirmResult.InvalidCode>(r);
    }

    [Fact]
    public async Task ConfirmAsync_MalformedCode_IsInvalidRequest_AndNeverTouchesDatabase()
    {
        var c = new FakeChallenges { Attempt = Live(1) };

        var r = await Build(new FakeUsers(), c, new FakeUnitOfWork())
            .ConfirmAsync(AttemptId, "12ab6", null, default);

        Assert.IsType<ConfirmResult.InvalidRequest>(r);
        Assert.Null(c.LastAttemptId);
    }

    [Fact]
    public async Task ConfirmAsync_MissingAttemptId_IsInvalidRequest_AndNeverTouchesDatabase()
    {
        var c = new FakeChallenges { Attempt = Live(1) };

        var r = await Build(new FakeUsers(), c, new FakeUnitOfWork())
            .ConfirmAsync(null, CorrectCode, null, default);

        var invalid = Assert.IsType<ConfirmResult.InvalidRequest>(r);
        Assert.Contains("attemptId", invalid.Errors.Keys);
        Assert.Null(c.LastAttemptId);
    }

    [Fact]
    public async Task ConfirmAsync_Token_ActivatesTheAttemptFoundByItsHash()
    {
        byte[] raw = ConfirmationToken.New();
        byte[] stored = CodeProtector.ProtectBytes(raw, Encoding.UTF8.GetBytes(CodeKey));
        var u = new FakeUsers();
        RegistrationChallenge attempt = Live(0, ChallengeMethod.MagicLink, stored);
        var c = new FakeChallenges { Attempt = attempt };
        var w = new FakeUnitOfWork();

        var r = await Build(u, c, w)
            .ConfirmAsync(null, null, ConfirmationToken.Encode(raw), default);

        Assert.IsType<ConfirmResult.Succeeded>(r);
        Assert.Equal(UserId, u.ActivatedId);
        Assert.False(attempt.IsLive);
        Assert.Equal(1, w.SaveCount);
    }

    [Fact]
    public async Task ConfirmAsync_UnknownToken_IsInvalidCode_AndSpendsNothing()
    {
        RegistrationChallenge attempt = Live(0, ChallengeMethod.MagicLink, CodeProtector.ProtectBytes(
            ConfirmationToken.New(), Encoding.UTF8.GetBytes(CodeKey)));
        var c = new FakeChallenges { Attempt = attempt };

        var r = await Build(new FakeUsers(), c, new FakeUnitOfWork())
            .ConfirmAsync(null, null, ConfirmationToken.Encode(ConfirmationToken.New()), default);

        Assert.IsType<ConfirmResult.InvalidCode>(r);
        Assert.True(attempt.IsLive);
    }

    [Fact]
    public async Task ConfirmAsync_TokenIsNotBase64_IsInvalidCode_WithoutTouchingDatabase()
    {
        var c = new FakeChallenges { Attempt = Live(0) };

        var r = await Build(new FakeUsers(), c, new FakeUnitOfWork())
            .ConfirmAsync(null, null, "not a token!", default);

        Assert.IsType<ConfirmResult.InvalidCode>(r);
        Assert.Null(c.LastSecretHash);
    }

    [Fact]
    public async Task ConfirmAsync_EmptyToken_IsInvalidRequest()
    {
        var r = await Build(new FakeUsers(), new FakeChallenges { Attempt = Live(0) },
                new FakeUnitOfWork())
            .ConfirmAsync(null, null, "", default);

        Assert.Contains("token", Assert.IsType<ConfirmResult.InvalidRequest>(r).Errors.Keys);
    }

    [Fact]
    public async Task ConfirmAsync_CodeRequest_CarriesNoToken()
    {
        var c = new FakeChallenges { Attempt = Live(1) };

        var r = await Build(new FakeUsers(), c, new FakeUnitOfWork())
            .ConfirmAsync(AttemptId, CorrectCode, null, default);

        Assert.IsType<ConfirmResult.Succeeded>(r);
        Assert.Null(c.LastSecretHash);
    }

    [Fact]
    public async Task ConfirmAsync_EmptyAttemptId_IsInvalidRequest()
    {
        var r = await Build(new FakeUsers(), new FakeChallenges { Attempt = Live(1) },
                new FakeUnitOfWork())
            .ConfirmAsync(Guid.Empty, CorrectCode, null, default);

        Assert.Contains("attemptId", Assert.IsType<ConfirmResult.InvalidRequest>(r).Errors.Keys);
    }
}

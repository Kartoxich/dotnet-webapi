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

    private static AttemptInfo Live(int attempts) => new(AttemptId, UserId, CorrectHash, attempts);

    private static readonly IOptions<CodeOptions> Options = Microsoft.Extensions.Options.Options.Create(
        new CodeOptions { MaxAttempts = 5, PerMinute = 10, TtlMinutes = 10, Key = CodeKey });

    private static ConfirmHandler Build(FakeUsers u, FakeChallenges c, FakeUnitOfWork w)
    {
        var attemptConfirmation = new AttemptConfirmation(u, c, w, new CapturingAudit());

        return new ConfirmHandler(
            new CodeConfirmation(c, attemptConfirmation, w, Options, new CapturingAudit()),
            new TokenConfirmation(c, attemptConfirmation, Options, new CapturingAudit()),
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
    public async Task ConfirmAsync_CorrectCode_ChecksThenActivatesInCommittedTransactions()
    {
        var c = new FakeChallenges { Attempt = Live(1) };
        var w = new FakeUnitOfWork();

        var r = await Build(new FakeUsers(), c, w).ConfirmAsync(AttemptId, CorrectCode, null, default);

        Assert.IsType<ConfirmResult.Succeeded>(r);
        Assert.Equal(2, w.TransactionCount);
        Assert.Equal(2, w.CommittedCount);
        Assert.True(c.MarkConsumedCalled);
    }

    [Fact]
    public async Task ConfirmAsync_LostActivation_ConsumesNothingAndSavesNothing()
    {
        var u = new FakeUsers { ActivationResult = false };
        var c = new FakeChallenges { Attempt = Live(1) };
        var w = new FakeUnitOfWork();

        var r = await Build(u, c, w).ConfirmAsync(AttemptId, CorrectCode, null, default);

        Assert.IsType<ConfirmResult.InvalidCode>(r);
        Assert.False(c.MarkConsumedCalled);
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
                new FakeChallenges { Attempt = Live(1), ConsumeResult = false }, w)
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
        Assert.Equal(0, w.SaveCount);
    }

    [Fact]
    public async Task ConfirmAsync_AttemptsExactlyAtLimit_IsLockedOut()
    {
        var c = new FakeChallenges { Attempt = Live(5) };

        var r = await Build(new FakeUsers(), c, new FakeUnitOfWork())
            .ConfirmAsync(AttemptId, CorrectCode, null, default);

        Assert.IsType<ConfirmResult.AttemptsExhausted>(r);
        Assert.False(c.MarkConsumedCalled);
    }

    [Fact]
    public async Task ConfirmAsync_WrongCodeAfterLockoutReached_DoesNotChargeAgain()
    {
        var c = new FakeChallenges { Attempt = Live(6) };

        var r = await Build(new FakeUsers(), c, new FakeUnitOfWork())
            .ConfirmAsync(AttemptId, CorrectCode, null, default);

        Assert.IsType<ConfirmResult.AttemptsExhausted>(r);
        Assert.Equal(0, c.WrongAttemptCalls);
        Assert.False(c.MarkConsumedCalled);
    }

    [Fact]
    public async Task ConfirmAsync_WrongCode_SpendsExactlyOneAttempt()
    {
        var c = new FakeChallenges { Attempt = Live(1) };

        var r = await Build(new FakeUsers(), c, new FakeUnitOfWork())
            .ConfirmAsync(AttemptId, "222222", null, default);

        Assert.IsType<ConfirmResult.InvalidCode>(r);
        Assert.Equal(1, c.WrongAttemptCalls);
        Assert.Equal(5, c.LastMaxAttempts);
        Assert.False(c.MarkConsumedCalled);
    }

    [Fact]
    public async Task ConfirmAsync_FifthWrongInput_ChargesItAndAnswersWrongCode()
    {
        var c = new FakeChallenges { Attempt = Live(4) };

        var r = await Build(new FakeUsers(), c, new FakeUnitOfWork())
            .ConfirmAsync(AttemptId, "222222", null, default);

        Assert.IsType<ConfirmResult.InvalidCode>(r);
        Assert.Equal(1, c.WrongAttemptCalls);
    }

    [Fact]
    public async Task ConfirmAsync_ConsumeLost_RollsTheActivationBack()
    {
        var w = new FakeUnitOfWork();
        var c = new FakeChallenges { Attempt = Live(1), ConsumeResult = false };

        var r = await Build(new FakeUsers(), c, w).ConfirmAsync(AttemptId, CorrectCode, null, default);

        Assert.IsType<ConfirmResult.InvalidCode>(r);
        // Only the check commits; the activation transaction rolls back.
        Assert.Equal(2, w.TransactionCount);
        Assert.Equal(1, w.CommittedCount);
    }

    [Fact]
    public async Task ConfirmAsync_CorrectCode_SpendsNoAttempt()
    {
        var c = new FakeChallenges { Attempt = Live(1) };

        var r = await Build(new FakeUsers(), c, new FakeUnitOfWork())
            .ConfirmAsync(AttemptId, CorrectCode, null, default);

        Assert.IsType<ConfirmResult.Succeeded>(r);
        Assert.Equal(0, c.WrongAttemptCalls);
    }

    [Fact]
    public async Task ConfirmAsync_ChargeLost_ReturnsInvalidCode()
    {
        var c = new FakeChallenges { Attempt = Live(1), ChargeResult = false };

        var r = await Build(new FakeUsers(), c, new FakeUnitOfWork())
            .ConfirmAsync(AttemptId, "222222", null, default);

        Assert.IsType<ConfirmResult.InvalidCode>(r);
    }

    [Fact]
    public async Task ConfirmAsync_AlreadyConsumed_ReturnsInvalidCode()
    {
        var w = new FakeUnitOfWork();

        var r = await Build(new FakeUsers(),
            new FakeChallenges { Attempt = Live(1), ConsumeResult = false }, w)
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
        Assert.Equal(0, c.WrongAttemptCalls);
        Assert.False(c.MarkConsumedCalled);
    }

    [Fact]
    public async Task ConfirmAsync_NoLiveChallenge_ReturnsInvalidCode_AndSpendsNothing()
    {
        var c = new FakeChallenges { Attempt = null };

        var r = await Build(new FakeUsers(), c, new FakeUnitOfWork())
            .ConfirmAsync(AttemptId, CorrectCode, null, default);

        Assert.IsType<ConfirmResult.InvalidCode>(r);
        Assert.Equal(0, c.WrongAttemptCalls);
        Assert.False(c.MarkConsumedCalled);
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
        var c = new FakeChallenges { Attempt = Live(0), SecretHash = stored };
        var w = new FakeUnitOfWork();

        var r = await Build(u, c, w)
            .ConfirmAsync(null, null, ConfirmationToken.Encode(raw), default);

        Assert.IsType<ConfirmResult.Succeeded>(r);
        Assert.Equal(UserId, u.ActivatedId);
        Assert.True(c.MarkConsumedCalled);
        Assert.Equal(1, w.SaveCount);
    }

    [Fact]
    public async Task ConfirmAsync_UnknownToken_IsInvalidCode_AndSpendsNothing()
    {
        var c = new FakeChallenges
        {
            Attempt = Live(0),
            SecretHash = CodeProtector.ProtectBytes(
                ConfirmationToken.New(), Encoding.UTF8.GetBytes(CodeKey)),
        };

        var r = await Build(new FakeUsers(), c, new FakeUnitOfWork())
            .ConfirmAsync(null, null, ConfirmationToken.Encode(ConfirmationToken.New()), default);

        Assert.IsType<ConfirmResult.InvalidCode>(r);
        Assert.Equal(0, c.WrongAttemptCalls);
        Assert.False(c.MarkConsumedCalled);
    }

    [Fact]
    public async Task ConfirmAsync_TokenIsNotBase64_IsInvalidCode_WithoutTouchingDatabase()
    {
        var c = new FakeChallenges { Attempt = Live(0) };

        var r = await Build(new FakeUsers(), c, new FakeUnitOfWork())
            .ConfirmAsync(null, null, "not a token!", default);

        Assert.IsType<ConfirmResult.InvalidCode>(r);
        Assert.Null(c.LastSecretHash);
        Assert.False(c.MarkConsumedCalled);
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
        Assert.Null(c.SecretHash);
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

using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Login.Confirm;

/// <summary>Real Postgres: the row locks and the commit-on-return transaction are part of what is tested.</summary>
public class LoginConfirmHandlerTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);

    private LoginTestData Data => new(factory.Services, _time);

    // ---- success -------------------------------------------------------------------------

    [Fact]
    public async Task CorrectCode_SucceedsAndConsumesTheAttemptAsConfirmed()
    {
        User user = await Data.SeedUserAsync();
        var (id, secret) = await Data.SeedAttemptAsync(user.Id);

        var result = await ConfirmAsync(Otp(id, secret));

        var success = Assert.IsType<LoginConfirmResult.Success>(result);
        var jwt = factory.Services.GetRequiredService<IJwtService>();
        Assert.Equal(user.Id, jwt.ValidateAccess(success.Tokens.Access).UserId);
        Assert.Equal(user.Id, jwt.ValidateRefresh(success.Tokens.Refresh).UserId);

        LoginChallenge row = await Data.AttemptAsync(id);
        Assert.False(row.IsLive);
        Assert.Equal(LoginChallengeConsumedReason.Confirmed, row.ConsumedReason);
    }

    [Fact]
    public async Task SameCodeTwice_SecondCallIsInvalidCode()
    {
        User user = await Data.SeedUserAsync();
        var (id, secret) = await Data.SeedAttemptAsync(user.Id);
        await ConfirmAsync(Otp(id, secret));

        var second = await ConfirmAsync(Otp(id, secret));

        Assert.IsType<LoginConfirmResult.InvalidCode>(second);
    }

    [Fact]
    public async Task CorrectMagicLink_Succeeds()
    {
        User user = await Data.SeedUserAsync();
        var (id, secret) = await Data.SeedAttemptAsync(user.Id, ChallengeMethod.MagicLink);

        var result = await ConfirmAsync(new LoginConfirmRequest(null, null, LoginToken.Format(id, secret)));

        Assert.IsType<LoginConfirmResult.Success>(result);
        Assert.Equal(LoginChallengeConsumedReason.Confirmed, (await Data.AttemptAsync(id)).ConsumedReason);
    }

    // ---- wrong secrets and the attempt counter -------------------------------------------

    [Fact]
    public async Task WrongCode_IsInvalidCodeAndCountsOneAttempt()
    {
        User user = await Data.SeedUserAsync();
        var (id, secret) = await Data.SeedAttemptAsync(user.Id);

        var result = await ConfirmAsync(Otp(id, LoginTestData.WrongCode(secret)));

        Assert.IsType<LoginConfirmResult.InvalidCode>(result);
        LoginChallenge row = await Data.AttemptAsync(id);
        Assert.Equal(1, row.Attempts);
        Assert.True(row.IsLive);
    }

    [Fact]
    public async Task FourWrongCodesThenTheRightOne_StillSucceeds()
    {
        User user = await Data.SeedUserAsync();
        var (id, secret) = await Data.SeedAttemptAsync(user.Id);

        for (int i = 0; i < 4; i++)
        {
            Assert.IsType<LoginConfirmResult.InvalidCode>(await ConfirmAsync(Otp(id, LoginTestData.WrongCode(secret))));
        }

        Assert.IsType<LoginConfirmResult.Success>(await ConfirmAsync(Otp(id, secret)));
    }

    [Fact]
    public async Task FifthWrongCode_IsStillInvalidCode_ButBurnsTheAttempt_AndTheNextCallIsExhausted()
    {
        User user = await Data.SeedUserAsync();
        var (id, secret) = await Data.SeedAttemptAsync(user.Id);

        for (int i = 0; i < 5; i++)
        {
            Assert.IsType<LoginConfirmResult.InvalidCode>(await ConfirmAsync(Otp(id, LoginTestData.WrongCode(secret))));
        }

        LoginChallenge row = await Data.AttemptAsync(id);
        Assert.Equal(LoginChallengeConsumedReason.AttemptsExhausted, row.ConsumedReason);
        Assert.Equal(5, row.Attempts);

        // Even the correct code is now refused.
        Assert.IsType<LoginConfirmResult.AttemptsExhausted>(await ConfirmAsync(Otp(id, secret)));
        Assert.Equal(5, (await Data.AttemptAsync(id)).Attempts);
    }

    [Fact]
    public async Task WrongMagicLinkSecret_IsInvalidCodeAndDoesNotCount()
    {
        User user = await Data.SeedUserAsync();
        var (id, _) = await Data.SeedAttemptAsync(user.Id, ChallengeMethod.MagicLink);
        string forged = LoginToken.Format(id, FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain.ConfirmationToken.Encode(
            FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain.ConfirmationToken.New()));

        var result = await ConfirmAsync(new LoginConfirmRequest(null, null, forged));

        Assert.IsType<LoginConfirmResult.InvalidCode>(result);
        LoginChallenge row = await Data.AttemptAsync(id);
        Assert.Equal(0, row.Attempts);
        Assert.True(row.IsLive);
    }

    // ---- attempt state: all look the same to the caller ----------------------------------

    [Fact]
    public async Task UnknownAttempt_IsInvalidCode()
    {
        var result = await ConfirmAsync(Otp(Guid.NewGuid(), "123456"));

        Assert.IsType<LoginConfirmResult.InvalidCode>(result);
    }

    [Fact]
    public async Task ReplacedAttempt_IsInvalidCodeEvenWithTheRightCode()
    {
        User user = await Data.SeedUserAsync();
        var (id, secret) = await Data.SeedAttemptAsync(user.Id);
        await Data.ConsumeAsync(id, LoginChallengeConsumedReason.Replaced);

        Assert.IsType<LoginConfirmResult.InvalidCode>(await ConfirmAsync(Otp(id, secret)));
    }

    [Fact]
    public async Task ExpiredAttempt_IsInvalidCode_AndTheCounterIsUntouched()
    {
        User user = await Data.SeedUserAsync();
        var (id, secret) = await Data.SeedAttemptAsync(user.Id);
        _time.Advance(LoginTestData.Ttl);

        var withRight = await ConfirmAsync(Otp(id, secret));
        var withWrong = await ConfirmAsync(Otp(id, LoginTestData.WrongCode(secret)));

        Assert.IsType<LoginConfirmResult.InvalidCode>(withRight);
        Assert.IsType<LoginConfirmResult.InvalidCode>(withWrong);
        LoginChallenge row = await Data.AttemptAsync(id);
        Assert.Equal(0, row.Attempts);
        Assert.True(row.IsLive);
    }

    [Fact]
    public async Task JustBeforeExpiry_StillWorks()
    {
        User user = await Data.SeedUserAsync();
        var (id, secret) = await Data.SeedAttemptAsync(user.Id);
        _time.Advance(LoginTestData.Ttl - TimeSpan.FromSeconds(1));

        Assert.IsType<LoginConfirmResult.Success>(await ConfirmAsync(Otp(id, secret)));
    }

    [Fact]
    public async Task MethodMismatch_IsInvalidCodeAndDoesNotCount()
    {
        User user = await Data.SeedUserAsync();
        var (id, secret) = await Data.SeedAttemptAsync(user.Id, ChallengeMethod.MagicLink);

        var result = await ConfirmAsync(Otp(id, "123456"));

        Assert.IsType<LoginConfirmResult.InvalidCode>(result);
        Assert.Equal(0, (await Data.AttemptAsync(id)).Attempts);
        Assert.NotEmpty(secret);
    }

    // ---- user state ----------------------------------------------------------------------

    [Theory]
    [InlineData(UserStatus.Pending)]
    [InlineData(UserStatus.Blocked)]
    [InlineData(UserStatus.Deleting)]
    [InlineData(UserStatus.Deleted)]
    public async Task UserTurnedInactive_IsInvalidCredentials_ConsumesTheAttempt_AndTheNextCallIsInvalidCode(
        UserStatus status)
    {
        User user = await Data.SeedUserAsync();
        var (id, secret) = await Data.SeedAttemptAsync(user.Id);
        await Data.SetStatusAsync(user.Id, status);

        var first = await ConfirmAsync(Otp(id, secret));
        var second = await ConfirmAsync(Otp(id, secret));

        Assert.IsType<LoginConfirmResult.InvalidCredentials>(first);
        Assert.Equal(LoginChallengeConsumedReason.UserInactive, (await Data.AttemptAsync(id)).ConsumedReason);
        Assert.IsType<LoginConfirmResult.InvalidCode>(second);
    }

    // ---- failures ------------------------------------------------------------------------

    [Fact]
    public async Task SigningFails_IsUnavailable_AndTheAttemptStaysConfirmable()
    {
        User user = await Data.SeedUserAsync();
        var (id, secret) = await Data.SeedAttemptAsync(user.Id);

        var failed = await ConfirmAsync(Otp(id, secret), tokens: new FailingTokenIssuer());

        Assert.IsType<LoginConfirmResult.Unavailable>(failed);
        LoginChallenge row = await Data.AttemptAsync(id);
        Assert.True(row.IsLive);
        Assert.Equal(0, row.Attempts);

        Assert.IsType<LoginConfirmResult.Success>(await ConfirmAsync(Otp(id, secret)));
    }

    [Fact]
    public async Task DatabaseFails_IsUnavailable_NotAnInvalidCode()
    {
        User user = await Data.SeedUserAsync();
        var (id, secret) = await Data.SeedAttemptAsync(user.Id);

        var result = await ConfirmAsync(Otp(id, secret), uow: new ThrowingUnitOfWork());

        Assert.IsType<LoginConfirmResult.Unavailable>(result);
    }

    [Fact]
    public async Task Cancellation_IsNotSwallowedAsUnavailable()
    {
        User user = await Data.SeedUserAsync();
        var (id, secret) = await Data.SeedAttemptAsync(user.Id);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            ConfirmAsync(Otp(id, secret), ct: cts.Token));
    }

    [Fact]
    public async Task InvalidRequest_ReturnsFieldErrorsWithoutTouchingTheDatabase()
    {
        var result = await ConfirmAsync(new LoginConfirmRequest(null, "abc", null), uow: new ThrowingUnitOfWork());

        var invalid = Assert.IsType<LoginConfirmResult.InvalidRequest>(result);
        Assert.Contains("attemptId", invalid.Errors.Keys);
        Assert.Contains("code", invalid.Errors.Keys);
    }

    // ---- concurrency ---------------------------------------------------------------------

    [Fact]
    public async Task TenParallelWrongCodes_CountExactlyFiveAttempts_ThenTheAttemptIsBurnt()
    {
        User user = await Data.SeedUserAsync();
        var (id, secret) = await Data.SeedAttemptAsync(user.Id);
        LoginConfirmRequest wrong = Otp(id, LoginTestData.WrongCode(secret));

        LoginConfirmResult[] results = await Task.WhenAll(
            Enumerable.Range(0, 10).Select(_ => ConfirmAsync(wrong)));

        LoginChallenge row = await Data.AttemptAsync(id);
        Assert.Equal(5, row.Attempts);
        Assert.Equal(LoginChallengeConsumedReason.AttemptsExhausted, row.ConsumedReason);
        Assert.Equal(5, results.Count(r => r is LoginConfirmResult.InvalidCode));
        Assert.Equal(5, results.Count(r => r is LoginConfirmResult.AttemptsExhausted));
    }

    [Fact]
    public async Task TenParallelCorrectCodes_ExactlyOneSucceeds()
    {
        User user = await Data.SeedUserAsync();
        var (id, secret) = await Data.SeedAttemptAsync(user.Id);

        LoginConfirmResult[] results = await Task.WhenAll(
            Enumerable.Range(0, 10).Select(_ => ConfirmAsync(Otp(id, secret))));

        Assert.Equal(1, results.Count(r => r is LoginConfirmResult.Success));
        Assert.Equal(9, results.Count(r => r is LoginConfirmResult.InvalidCode));
    }

    [Fact]
    public async Task ConfirmWaitsForTheRowLock_AndCountsItsAttemptOnlyAfterTheLockIsReleased()
    {
        User user = await Data.SeedUserAsync();
        var (id, secret) = await Data.SeedAttemptAsync(user.Id);
        string connectionString = factory.Services.GetRequiredService<IConfiguration>()
            .GetConnectionString("Default")!;

        // Another transaction holds the user row, exactly what a concurrent confirm does.
        await using var holder = new NpgsqlConnection(connectionString);
        await holder.OpenAsync();
        await using NpgsqlTransaction tx = await holder.BeginTransactionAsync();
        await using (var lockUser = new NpgsqlCommand("SELECT id FROM users WHERE id = @id FOR UPDATE", holder, tx))
        {
            lockUser.Parameters.AddWithValue("id", user.Id);
            await lockUser.ExecuteScalarAsync();
        }

        Task<LoginConfirmResult> waiting = ConfirmAsync(Otp(id, LoginTestData.WrongCode(secret)));
        await Task.Delay(TimeSpan.FromMilliseconds(750));

        Assert.False(waiting.IsCompleted, "confirm must block on the row lock");
        Assert.Equal(0, (await Data.AttemptAsync(id)).Attempts);

        await tx.CommitAsync();
        var result = await waiting.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.IsType<LoginConfirmResult.InvalidCode>(result);
        Assert.Equal(1, (await Data.AttemptAsync(id)).Attempts);
    }

    // ---- logs ----------------------------------------------------------------------------

    [Fact]
    public async Task Logs_NeverContainTheCodeTheTokenOrTheEmail()
    {
        User user = await Data.SeedUserAsync();
        var (otpId, otpSecret) = await Data.SeedAttemptAsync(user.Id);
        var audit = new CapturingAudit();

        await ConfirmAsync(Otp(otpId, LoginTestData.WrongCode(otpSecret)), audit: audit);
        await ConfirmAsync(Otp(otpId, otpSecret), audit: audit);
        await ConfirmAsync(Otp(otpId, otpSecret), audit: audit);

        string all = audit.Text;
        Assert.Contains(AuthAuditEvents.LoginConfirmCodeMismatch, all);
        Assert.Contains(AuthAuditEvents.LoginConfirmSucceeded, all);
        Assert.DoesNotContain(otpSecret, all);
        Assert.DoesNotContain(LoginTestData.WrongCode(otpSecret), all);
        Assert.DoesNotContain(user.Email, all);
    }

    // ---- helpers -------------------------------------------------------------------------

    private static LoginConfirmRequest Otp(Guid attemptId, string code) => new(attemptId, code, null);

    private async Task<LoginConfirmResult> ConfirmAsync(
        LoginConfirmRequest request,
        IUnitOfWork? uow = null,
        ITokenPairIssuer? tokens = null,
        IAuthAudit? audit = null,
        CancellationToken ct = default)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var handler = new LoginConfirmHandler(
            scope.ServiceProvider.GetRequiredService<ILoginChallenges>(),
            uow ?? scope.ServiceProvider.GetRequiredService<IUnitOfWork>(),
            tokens ?? scope.ServiceProvider.GetRequiredService<ITokenPairIssuer>(),
            LoginTestData.LoginOptionsFor(),
            LoginTestData.CodeOptionsFor(),
            _time,
            audit ?? new CapturingAudit());

        return await handler.ConfirmAsync(request, ct);
    }
}

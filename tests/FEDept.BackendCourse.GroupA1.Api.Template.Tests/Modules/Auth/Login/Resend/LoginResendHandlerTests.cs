using System.Text;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login.Resend;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Login.Resend;

public class LoginResendHandlerTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly byte[] KeyBytes = Encoding.UTF8.GetBytes(LoginTestData.Key);

    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly FakeEmailSender _sender = new();

    private LoginTestData Data => new(factory.Services, _time);

    // ---- success -------------------------------------------------------------------------

    [Fact]
    public async Task AfterThePause_SendsANewSecretForTheSameAttemptAndSameMethod()
    {
        User user = await Data.SeedUserAsync();
        var (id, oldSecret) = await Data.SeedAttemptAsync(user.Id);
        _time.Advance(LoginTestData.Cooldown);

        var result = await ResendAsync(id);

        var accepted = Assert.IsType<LoginResendResult.Accepted>(result);
        Assert.Equal(id, accepted.Ticket.AttemptId);
        Assert.Equal(ChallengeMethod.Otp, accepted.Ticket.Method);
        Assert.Equal(_time.GetUtcNow() + LoginTestData.Ttl, accepted.Ticket.ExpiresAt);

        ConfirmationMessage mail = Assert.Single(_sender.Sent);
        Assert.Equal(user.Email, mail.Email);
        Assert.Equal(ConfirmationPurpose.Login, mail.Purpose);
        Assert.NotEqual(oldSecret, mail.Secret);

        LoginChallenge row = await Data.AttemptAsync(id);
        Assert.True(CodeProtector.Matches(mail.Secret, KeyBytes, row.SecretHash));
        Assert.False(CodeProtector.Matches(oldSecret, KeyBytes, row.SecretHash));
        Assert.Equal(_time.GetUtcNow(), row.LastSentAt);
    }

    [Fact]
    public async Task Resend_ResetsTheWrongEntryCounter()
    {
        User user = await Data.SeedUserAsync();
        var (id, _) = await Data.SeedAttemptAsync(user.Id);
        await Data.WrongEntriesAsync(id, 3);
        _time.Advance(LoginTestData.Cooldown);

        await ResendAsync(id);

        Assert.Equal(0, (await Data.AttemptAsync(id)).Attempts);
    }

    [Fact]
    public async Task MagicLink_StaysAMagicLinkAndTheTokenNamesTheSameAttempt()
    {
        User user = await Data.SeedUserAsync();
        var (id, _) = await Data.SeedAttemptAsync(user.Id, ChallengeMethod.MagicLink);
        _time.Advance(LoginTestData.Cooldown);

        var result = await ResendAsync(id);

        var accepted = Assert.IsType<LoginResendResult.Accepted>(result);
        Assert.Equal(ChallengeMethod.MagicLink, accepted.Ticket.Method);
        Assert.True(LoginToken.TryParse(Assert.Single(_sender.Sent).Secret, out Guid named, out _));
        Assert.Equal(id, named);
    }

    [Fact]
    public async Task ExpiredAttempt_CanBeResent_AndWorksAgain()
    {
        User user = await Data.SeedUserAsync();
        var (id, _) = await Data.SeedAttemptAsync(user.Id);
        _time.Advance(LoginTestData.Ttl + TimeSpan.FromMinutes(1));

        var result = await ResendAsync(id);

        Assert.IsType<LoginResendResult.Accepted>(result);
        Assert.False((await Data.AttemptAsync(id)).IsExpired(_time.GetUtcNow(), LoginTestData.Ttl));
    }

    // ---- throttle ------------------------------------------------------------------------

    [Fact]
    public async Task InsideThePause_IsThrottledWithTimeLeft_AndChangesAndSendsNothing()
    {
        User user = await Data.SeedUserAsync();
        var (id, _) = await Data.SeedAttemptAsync(user.Id);
        byte[] before = (await Data.AttemptAsync(id)).SecretHash;
        _time.Advance(TimeSpan.FromSeconds(20));

        var result = await ResendAsync(id);

        var throttled = Assert.IsType<LoginResendResult.Throttled>(result);
        Assert.Equal(TimeSpan.FromSeconds(40), throttled.RetryAfter);
        Assert.Empty(_sender.Sent);
        Assert.Equal(before, (await Data.AttemptAsync(id)).SecretHash);
    }

    // ---- attempt and user state ----------------------------------------------------------

    [Fact]
    public async Task UnknownAttempt_IsInvalidAttempt()
    {
        Assert.IsType<LoginResendResult.InvalidAttempt>(await ResendAsync(Guid.NewGuid()));
        Assert.Empty(_sender.Sent);
    }

    [Fact]
    public async Task ExhaustedAttempt_IsAttemptsExhausted()
    {
        User user = await Data.SeedUserAsync();
        var (id, _) = await Data.SeedAttemptAsync(user.Id);
        await Data.ConsumeAsync(id, LoginChallengeConsumedReason.AttemptsExhausted);
        _time.Advance(LoginTestData.Cooldown);

        Assert.IsType<LoginResendResult.AttemptsExhausted>(await ResendAsync(id));
        Assert.Empty(_sender.Sent);
    }

    [Theory]
    [InlineData(LoginChallengeConsumedReason.Confirmed)]
    [InlineData(LoginChallengeConsumedReason.Replaced)]
    [InlineData(LoginChallengeConsumedReason.UserInactive)]
    public async Task OtherwiseConsumedAttempt_IsInvalidAttempt(LoginChallengeConsumedReason reason)
    {
        User user = await Data.SeedUserAsync();
        var (id, _) = await Data.SeedAttemptAsync(user.Id);
        await Data.ConsumeAsync(id, reason);
        _time.Advance(LoginTestData.Cooldown);

        Assert.IsType<LoginResendResult.InvalidAttempt>(await ResendAsync(id));
        Assert.Empty(_sender.Sent);
    }

    [Fact]
    public async Task UserTurnedInactive_IsInvalidAttempt_ConsumesTheAttemptAndSendsNothing()
    {
        User user = await Data.SeedUserAsync();
        var (id, _) = await Data.SeedAttemptAsync(user.Id);
        await Data.SetStatusAsync(user.Id, UserStatus.Pending);
        _time.Advance(LoginTestData.Cooldown);

        var result = await ResendAsync(id);

        Assert.IsType<LoginResendResult.InvalidAttempt>(result);
        Assert.Equal(LoginChallengeConsumedReason.UserInactive, (await Data.AttemptAsync(id)).ConsumedReason);
        Assert.Empty(_sender.Sent);
    }

    [Fact]
    public async Task EmptyAttemptId_IsInvalidRequest()
    {
        var result = await ResendAsync(null);

        var invalid = Assert.IsType<LoginResendResult.InvalidRequest>(result);
        Assert.Equal(["attemptId"], invalid.Errors.Keys);
    }

    // ---- failures ------------------------------------------------------------------------

    [Fact]
    public async Task MailFails_KeepsTheNewSecret_ReturnsTheTicket_AndALaterResendWorks()
    {
        User user = await Data.SeedUserAsync();
        var (id, oldSecret) = await Data.SeedAttemptAsync(user.Id);
        _time.Advance(LoginTestData.Cooldown);

        var failed = await ResendAsync(id, sender: new BrokenEmailSender());

        var mailFailed = Assert.IsType<LoginResendResult.MailFailed>(failed);
        Assert.Equal(id, mailFailed.Ticket.AttemptId);
        LoginChallenge row = await Data.AttemptAsync(id);
        Assert.False(CodeProtector.Matches(oldSecret, KeyBytes, row.SecretHash));

        // The pause holds even after a failed mail, so this is not an email bomb.
        Assert.IsType<LoginResendResult.Throttled>(await ResendAsync(id));

        _time.Advance(LoginTestData.Cooldown);
        Assert.IsType<LoginResendResult.Accepted>(await ResendAsync(id));
    }

    [Fact]
    public async Task DatabaseFails_IsUnavailable_AndSendsNothing()
    {
        User user = await Data.SeedUserAsync();
        var (id, _) = await Data.SeedAttemptAsync(user.Id);
        _time.Advance(LoginTestData.Cooldown);

        var result = await ResendAsync(id, uow: new ThrowingUnitOfWork());

        Assert.IsType<LoginResendResult.Unavailable>(result);
        Assert.Empty(_sender.Sent);
    }

    // ---- concurrency ---------------------------------------------------------------------

    [Fact]
    public async Task TenParallelResends_SendExactlyOneEmail()
    {
        User user = await Data.SeedUserAsync();
        var (id, _) = await Data.SeedAttemptAsync(user.Id);
        _time.Advance(LoginTestData.Cooldown);

        LoginResendResult[] results = await Task.WhenAll(
            Enumerable.Range(0, 10).Select(_ => ResendAsync(id)));

        Assert.Equal(1, results.Count(r => r is LoginResendResult.Accepted));
        Assert.Equal(9, results.Count(r => r is LoginResendResult.Throttled));
        Assert.Single(_sender.Sent);
    }

    // ---- logs ----------------------------------------------------------------------------

    [Fact]
    public async Task Logs_NeverContainTheSecretOrTheEmail()
    {
        User user = await Data.SeedUserAsync();
        var (id, _) = await Data.SeedAttemptAsync(user.Id);
        _time.Advance(LoginTestData.Cooldown);
        var logger = new ListLogger<LoginResendHandler>();

        await ResendAsync(id, logger: logger);
        await ResendAsync(id, logger: logger);

        string all = logger.All;
        Assert.Contains(AuthAuditEvents.LoginResendSucceeded, all);
        Assert.Contains(AuthAuditEvents.LoginResendThrottled, all);
        Assert.DoesNotContain(_sender.Sent[0].Secret, all);
        Assert.DoesNotContain(user.Email, all);
    }

    // ---- helpers -------------------------------------------------------------------------

    private async Task<LoginResendResult> ResendAsync(
        Guid? attemptId,
        IEmailSender? sender = null,
        IUnitOfWork? uow = null,
        ILogger<LoginResendHandler>? logger = null)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var handler = new LoginResendHandler(
            scope.ServiceProvider.GetRequiredService<ILoginChallenges>(),
            uow ?? scope.ServiceProvider.GetRequiredService<IUnitOfWork>(),
            TestMailer.Create(sender ?? _sender),
            LoginTestData.LoginOptionsFor(),
            LoginTestData.CodeOptionsFor(),
            LoginTestData.ResendOptionsFor(),
            _time,
            logger ?? NullLogger<LoginResendHandler>.Instance);

        return await handler.ResendAsync(new LoginResendRequest(attemptId), default);
    }
}

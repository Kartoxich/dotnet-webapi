using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Persistence;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Login;

/// <summary>Real Postgres: the replace-then-insert order and the locks need the real index.</summary>
public class ConfirmationLoginCompletionTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private const string LoginKey = "login-key-login-key-login-key-login-key-123";

    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly FakeEmailSender _sender = new();

    // ---- happy path ----------------------------------------------------------------------

    [Fact]
    public async Task NoLiveAttempt_CreatesOneAttemptAndSendsOneEmailToTheUser()
    {
        User user = await SeedUserAsync();

        LoginResult result = await CompleteAsync(user.Id);

        var required = Assert.IsType<LoginResult.ConfirmationRequired>(result);
        Assert.Equal(ChallengeMethod.Otp, required.Ticket.Method);
        Assert.Equal(TimeSpan.FromMinutes(10), required.Ticket.Ttl);
        Assert.Equal(TimeSpan.FromSeconds(60), required.Ticket.ResendAfter);

        ConfirmationMessage mail = Assert.Single(_sender.Sent);
        Assert.Equal(user.Email, mail.Email);
        Assert.Equal(ConfirmationPurpose.Login, mail.Purpose);
        Assert.Matches(@"^\d{6}$", mail.Secret);

        LoginChallenge row = Assert.Single(await AttemptsAsync(user.Id));
        Assert.Equal(required.Ticket.AttemptId, row.Id);
        Assert.True(row.IsLive);
    }

    [Fact]
    public async Task MagicLink_EmailCarriesATokenThatNamesTheAttempt()
    {
        User user = await SeedUserAsync();

        var result = Assert.IsType<LoginResult.ConfirmationRequired>(
            await CompleteAsync(user.Id, method: "magic_link"));

        ConfirmationMessage mail = Assert.Single(_sender.Sent);
        Assert.True(LoginToken.TryParse(mail.Secret, out Guid id, out _));
        Assert.Equal(result.Ticket.AttemptId, id);
    }

    [Fact]
    public async Task StoredHashIsNotTheSecretItself()
    {
        User user = await SeedUserAsync();
        await CompleteAsync(user.Id);

        LoginChallenge row = Assert.Single(await AttemptsAsync(user.Id));

        Assert.NotEqual(_sender.Sent[0].Secret, Convert.ToHexString(row.SecretHash));
        Assert.Equal(32, row.SecretHash.Length);
    }

    // ---- throttle ------------------------------------------------------------------------

    [Fact]
    public async Task SecondLoginInsideThePause_IsThrottledWithTimeLeftAndSendsNothing()
    {
        User user = await SeedUserAsync();
        await CompleteAsync(user.Id);
        _time.Advance(TimeSpan.FromSeconds(20));

        LoginResult result = await CompleteAsync(user.Id);

        var throttled = Assert.IsType<LoginResult.Throttled>(result);
        Assert.Equal(TimeSpan.FromSeconds(40), throttled.RetryAfter);
        Assert.Single(_sender.Sent);
        Assert.Single(await AttemptsAsync(user.Id));
    }

    [Fact]
    public async Task LoginAfterThePause_ReplacesTheOldAttemptAndLeavesExactlyOneLive()
    {
        User user = await SeedUserAsync();
        var first = Assert.IsType<LoginResult.ConfirmationRequired>(await CompleteAsync(user.Id));
        _time.Advance(TimeSpan.FromSeconds(60));

        var second = Assert.IsType<LoginResult.ConfirmationRequired>(await CompleteAsync(user.Id));

        List<LoginChallenge> rows = await AttemptsAsync(user.Id);
        Assert.Equal(2, rows.Count);
        LoginChallenge old = rows.Single(r => r.Id == first.Ticket.AttemptId);
        Assert.Equal(LoginChallengeConsumedReason.Replaced, old.ConsumedReason);
        Assert.Equal(second.Ticket.AttemptId, Assert.Single(rows, r => r.IsLive).Id);
        Assert.Equal(2, _sender.Sent.Count);
    }

    // ---- user state ----------------------------------------------------------------------

    [Fact]
    public async Task UserNotActiveAtLockTime_ReturnsInvalidCredentialsWithoutEmailOrAttempt()
    {
        User user = await SeedUserAsync(requireConfirmation: true); // pending: not Active

        LoginResult result = await CompleteAsync(user.Id);

        Assert.IsType<LoginResult.InvalidCredentials>(result);
        Assert.Empty(_sender.Sent);
        Assert.Empty(await AttemptsAsync(user.Id));
    }

    [Fact]
    public async Task UnknownUser_ReturnsInvalidCredentials()
    {
        Assert.IsType<LoginResult.InvalidCredentials>(await CompleteAsync(Guid.NewGuid()));
        Assert.Empty(_sender.Sent);
    }

    // ---- failures ------------------------------------------------------------------------

    [Fact]
    public async Task MailFails_KeepsTheAttemptAndReturnsMailFailedWithItsTicket()
    {
        User user = await SeedUserAsync();

        LoginResult result = await CompleteAsync(user.Id, sender: new BrokenEmailSender());

        var failed = Assert.IsType<LoginResult.MailFailed>(result);
        LoginChallenge row = Assert.Single(await AttemptsAsync(user.Id));
        Assert.Equal(failed.Ticket.AttemptId, row.Id);
        Assert.True(row.IsLive);
    }

    [Fact]
    public async Task MailFailsThenRetryInsidePause_IsThrottled_SoFailureIsNotAnEmailBomb()
    {
        User user = await SeedUserAsync();
        await CompleteAsync(user.Id, sender: new BrokenEmailSender());

        Assert.IsType<LoginResult.Throttled>(await CompleteAsync(user.Id));
    }

    [Fact]
    public async Task DatabaseFails_ReturnsUnavailableAndSendsNothing()
    {
        User user = await SeedUserAsync();
        await using var scope = factory.Services.CreateAsyncScope();

        var completion = Create(
            scope, new ThrowingUnitOfWork(), _sender, "otp", NullLogger<ConfirmationLoginCompletion>.Instance);
        LoginResult result = await completion.CompleteAsync(user.Id, default);

        Assert.IsType<LoginResult.Unavailable>(result);
        Assert.Empty(_sender.Sent);
    }

    // ---- logs ----------------------------------------------------------------------------

    [Fact]
    public async Task Logs_NeverContainTheSecretOrTheEmail()
    {
        User user = await SeedUserAsync();
        var logger = new ListLogger();

        await CompleteAsync(user.Id, logger: logger);

        Assert.NotEmpty(logger.Lines);
        string all = string.Join("\n", logger.Lines);
        Assert.DoesNotContain(_sender.Sent[0].Secret, all);
        Assert.DoesNotContain(user.Email, all);
        Assert.Contains(AuthAuditEvents.LoginChallengeCreated, all);
    }

    // ---- helpers -------------------------------------------------------------------------

    private async Task<LoginResult> CompleteAsync(
        Guid userId, string method = "otp", IEmailSender? sender = null, ILogger<ConfirmationLoginCompletion>? logger = null)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var completion = Create(
            scope, scope.ServiceProvider.GetRequiredService<IUnitOfWork>(),
            sender ?? _sender, method, logger ?? NullLogger<ConfirmationLoginCompletion>.Instance);
        return await completion.CompleteAsync(userId, default);
    }

    private ConfirmationLoginCompletion Create(
        AsyncServiceScope scope, IUnitOfWork uow, IEmailSender sender, string method,
        ILogger<ConfirmationLoginCompletion> logger) =>
        new(
            scope.ServiceProvider.GetRequiredService<ILoginChallenges>(),
            uow,
            TestMailer.Create(sender),
            Options.Create(new LoginOptions
            {
                ChallengeHmacKey = LoginKey,
                EmailConfirmationEnabled = true,
                EmailConfirmationMethod = method,
                FailureLimit = 5,
                FailureWindowMinutes = 15,
                PerMinute = 10,
            }),
            Options.Create(new CodeOptions { MaxAttempts = 5, PerMinute = 10, TtlMinutes = 10, Key = LoginKey + "x" }),
            Options.Create(new ResendOptions { CooldownSeconds = 60, PerMinute = 10 }),
            _time,
            logger);

    private async Task<User> SeedUserAsync(bool requireConfirmation = false)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        User user = User.Register($"cl-{Guid.NewGuid():N}@example.com", "hash", requireConfirmation);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private async Task<List<LoginChallenge>> AttemptsAsync(Guid userId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.LoginChallenges.AsNoTracking().Where(c => c.UserId == userId).ToListAsync();
    }

    private sealed class ThrowingUnitOfWork : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken ct = default) => throw new InvalidOperationException("db down");

        public Task<T> InTransactionAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct)
            => throw new InvalidOperationException("db down");
    }

    private sealed class ListLogger : ILogger<ConfirmationLoginCompletion>
    {
        public List<string> Lines { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Lines.Add(formatter(state, exception));
            if (exception is not null)
            {
                Lines.Add(exception.ToString());
            }
        }
    }
}

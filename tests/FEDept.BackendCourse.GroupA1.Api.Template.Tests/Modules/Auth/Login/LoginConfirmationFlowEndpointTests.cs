using System.Net;
using System.Text;
using System.Text.Json;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Persistence;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Login;

/// <summary>
/// The whole sign-in confirmation flow through HTTP, real Postgres, a fake mail sender that
/// lets the test read the secret. Every test gets its own host, so rate limit counters never leak.
/// </summary>
public class LoginConfirmationFlowEndpointTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private const string Password = "correct horse";

    private sealed record Host(
        WebApplicationFactory<Program> Factory, HttpClient Client, FakeEmailSender Mail, LogCapture Logs);

    private Host NewHost(string method = "otp", bool confirmationEnabled = true, IEmailSender? sender = null)
    {
        var mail = new FakeEmailSender();
        var logs = new LogCapture();

        WebApplicationFactory<Program> host = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Login:EmailConfirmationEnabled"] = confirmationEnabled.ToString(),
                    ["Login:EmailConfirmationMethod"] = method,
                    ["Login:PerMinute"] = "1000",
                    ["Code:PerMinute"] = "1000",
                    ["Resend:PerMinute"] = "1000",
                }));
            builder.ConfigureLogging(logging =>
            {
                logging.ClearProviders();
                logging.AddProvider(logs);
            });
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IEmailSender>(sender ?? mail);
            });
        });

        HttpClient client = host.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = false,
        });

        return new Host(host, client, mail, logs);
    }

    // ---- flag off ------------------------------------------------------------------------

    [Fact]
    public async Task FlagOff_LoginIsStillDirect_204WithCookies()
    {
        Host host = NewHost(confirmationEnabled: false);
        string email = await SeedAsync(host);

        var response = await LoginAsync(host, email);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(2, response.Headers.GetValues("Set-Cookie").Count());
        Assert.Empty(host.Mail.Sent);
    }

    // ---- OTP flow ------------------------------------------------------------------------

    [Fact]
    public async Task Login_Gets202AndTheEmailHoldsTheCode_ConfirmGives204WithValidCookies()
    {
        Host host = NewHost();
        (string email, Guid userId) = await SeedWithIdAsync(host);

        var login = await LoginAsync(host, email);

        Assert.Equal(HttpStatusCode.Accepted, login.StatusCode);
        Assert.False(login.Headers.Contains("Set-Cookie"));
        JsonElement ticket = await JsonAsync(login);
        Assert.True(ticket.GetProperty("confirmationRequired").GetBoolean());
        Assert.Equal("otp", ticket.GetProperty("method").GetString());
        string body = ticket.GetRawText();
        ConfirmationMessage mail = Assert.Single(host.Mail.Sent);
        Assert.DoesNotContain(mail.Secret, body);
        Assert.Matches(@"^\d{6}$", mail.Secret);

        var confirm = await host.Client.PostAsync("/auth/login/confirm", Json(new
        {
            attemptId = ticket.GetProperty("attemptId").GetGuid(), code = mail.Secret,
        }));

        Assert.Equal(HttpStatusCode.NoContent, confirm.StatusCode);
        Dictionary<string, string> cookies = CookieValues(confirm);
        Assert.Equal(["access_token", "refresh_token"], cookies.Keys.Order());
        var jwt = host.Factory.Services.GetRequiredService<IJwtService>();
        Assert.Equal(userId, jwt.ValidateAccess(cookies["access_token"]).UserId);
        Assert.Equal(userId, jwt.ValidateRefresh(cookies["refresh_token"]).UserId);
    }

    [Fact]
    public async Task TheSameCodeTwice_SecondTimeIs400WithoutCookies()
    {
        Host host = NewHost();
        (Guid attemptId, string code) = await StartLoginAsync(host);
        await ConfirmOtpAsync(host, attemptId, code);

        var second = await ConfirmOtpAsync(host, attemptId, code);

        Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode);
        Assert.False(second.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task FourWrongCodesThenTheRightOne_Succeeds()
    {
        Host host = NewHost();
        (Guid attemptId, string code) = await StartLoginAsync(host);

        for (int i = 0; i < 4; i++)
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await ConfirmOtpAsync(host, attemptId, WrongCode(code))).StatusCode);
        }

        Assert.Equal(HttpStatusCode.NoContent, (await ConfirmOtpAsync(host, attemptId, code)).StatusCode);
    }

    [Fact]
    public async Task FiveWrongCodes_AreFive400s_ThenThe429_EvenForTheRightCode()
    {
        Host host = NewHost();
        (Guid attemptId, string code) = await StartLoginAsync(host);

        for (int i = 0; i < 5; i++)
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await ConfirmOtpAsync(host, attemptId, WrongCode(code))).StatusCode);
        }

        var burnt = await ConfirmOtpAsync(host, attemptId, code);

        Assert.Equal(HttpStatusCode.TooManyRequests, burnt.StatusCode);
        Assert.Contains(AuthErrorTypes.AttemptsExhausted, await burnt.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ExpiredAttempt_Is400_AndTheAttemptsCounterIsUnchanged()
    {
        Host host = NewHost();
        (Guid attemptId, string code) = await StartLoginAsync(host);
        await MoveLastSentBackAsync(host, attemptId, TimeSpan.FromMinutes(11));

        var response = await ConfirmOtpAsync(host, attemptId, code);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, (await AttemptAsync(host, attemptId)).Attempts);
    }

    // ---- magic link ----------------------------------------------------------------------

    [Fact]
    public async Task MagicLinkFlow_TokenNamesTheAttempt_ConfirmWithOnlyTheToken_Gives204()
    {
        Host host = NewHost(method: "magic_link");
        string email = await SeedAsync(host);

        var login = await LoginAsync(host, email);

        Assert.Equal(HttpStatusCode.Accepted, login.StatusCode);
        Assert.Equal("magic_link", (await JsonAsync(login)).GetProperty("method").GetString());
        string token = Assert.Single(host.Mail.Sent).Secret;
        Assert.True(LoginToken.TryParse(token, out _, out _));

        var confirm = await host.Client.PostAsync("/auth/login/confirm", Json(new { token }));

        Assert.Equal(HttpStatusCode.NoContent, confirm.StatusCode);
        Assert.Equal(2, confirm.Headers.GetValues("Set-Cookie").Count());
    }

    [Fact]
    public async Task TokenTogetherWithCode_Is400Validation()
    {
        Host host = NewHost(method: "magic_link");
        string email = await SeedAsync(host);
        await LoginAsync(host, email);
        string token = host.Mail.Sent[0].Secret;

        var response = await host.Client.PostAsync(
            "/auth/login/confirm", Json(new { token, code = "123456", attemptId = Guid.NewGuid() }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("token", await response.Content.ReadAsStringAsync());
    }

    // ---- throttle and replace ------------------------------------------------------------

    [Fact]
    public async Task LoginTwiceInsideThePause_Is429WithSecondsLeft_AndOnlyOneEmail()
    {
        Host host = NewHost();
        string email = await SeedAsync(host);
        await LoginAsync(host, email);

        var second = await LoginAsync(host, email);

        Assert.Equal(HttpStatusCode.TooManyRequests, second.StatusCode);
        int retryAfter = int.Parse(second.Headers.GetValues("Retry-After").Single());
        Assert.InRange(retryAfter, 1, 60);
        Assert.Single(host.Mail.Sent);
    }

    [Fact]
    public async Task LoginAfterThePause_ReplacesTheOldAttempt_SoTheOldCodeStopsWorking()
    {
        Host host = NewHost();
        string email = await SeedAsync(host);
        var first = await JsonAsync(await LoginAsync(host, email));
        Guid oldAttempt = first.GetProperty("attemptId").GetGuid();
        string oldCode = host.Mail.Sent[0].Secret;
        await MoveLastSentBackAsync(host, oldAttempt, TimeSpan.FromSeconds(61));

        var second = await JsonAsync(await LoginAsync(host, email));

        Assert.NotEqual(oldAttempt, second.GetProperty("attemptId").GetGuid());
        Assert.Equal(LoginChallengeConsumedReason.Replaced, (await AttemptAsync(host, oldAttempt)).ConsumedReason);
        Assert.Equal(
            HttpStatusCode.BadRequest, (await ConfirmOtpAsync(host, oldAttempt, oldCode)).StatusCode);
    }

    // ---- resend --------------------------------------------------------------------------

    [Fact]
    public async Task ResendInsideThePause_Is429()
    {
        Host host = NewHost();
        (Guid attemptId, _) = await StartLoginAsync(host);

        var response = await ResendAsync(host, attemptId);

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.True(response.Headers.Contains("Retry-After"));
        Assert.Single(host.Mail.Sent);
    }

    [Fact]
    public async Task ResendAfterThePause_Gets202_OldCodeIsDead_NewCodeWorks_AttemptsAreReset()
    {
        Host host = NewHost();
        (Guid attemptId, string oldCode) = await StartLoginAsync(host);
        await ConfirmOtpAsync(host, attemptId, WrongCode(oldCode));
        await MoveLastSentBackAsync(host, attemptId, TimeSpan.FromSeconds(61));

        var resend = await ResendAsync(host, attemptId);

        Assert.Equal(HttpStatusCode.Accepted, resend.StatusCode);
        JsonElement ticket = await JsonAsync(resend);
        Assert.Equal(attemptId, ticket.GetProperty("attemptId").GetGuid());
        Assert.Equal("otp", ticket.GetProperty("method").GetString());
        Assert.Equal(2, host.Mail.Sent.Count);
        string newCode = host.Mail.Sent[1].Secret;
        Assert.Equal(0, (await AttemptAsync(host, attemptId)).Attempts);

        Assert.Equal(HttpStatusCode.BadRequest, (await ConfirmOtpAsync(host, attemptId, WrongCode(newCode))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await ConfirmOtpAsync(host, attemptId, newCode)).StatusCode);
    }

    [Fact]
    public async Task ResendOfAnExpiredAttempt_Works()
    {
        Host host = NewHost();
        (Guid attemptId, _) = await StartLoginAsync(host);
        await MoveLastSentBackAsync(host, attemptId, TimeSpan.FromMinutes(30));

        var resend = await ResendAsync(host, attemptId);

        Assert.Equal(HttpStatusCode.Accepted, resend.StatusCode);
        Assert.Equal(
            HttpStatusCode.NoContent, (await ConfirmOtpAsync(host, attemptId, host.Mail.Sent[1].Secret)).StatusCode);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"attemptId":"00000000-0000-0000-0000-000000000000"}""")]
    public async Task ResendWithoutAnAttemptId_Is400(string json)
    {
        Host host = NewHost();

        var response = await host.Client.PostAsync(
            "/auth/login/resend", new StringContent(json, Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ResendOfAnUnknownAttempt_Is400()
    {
        Host host = NewHost();

        var response = await ResendAsync(host, Guid.NewGuid());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(host.Mail.Sent);
    }

    // ---- user state ----------------------------------------------------------------------

    [Fact]
    public async Task UserTurnedPendingBetweenLoginAndConfirm_Is401_ConsumesTheAttempt_NextConfirmIs400()
    {
        Host host = NewHost();
        (string email, Guid userId) = await SeedWithIdAsync(host);
        var ticket = await JsonAsync(await LoginAsync(host, email));
        Guid attemptId = ticket.GetProperty("attemptId").GetGuid();
        string code = host.Mail.Sent[0].Secret;
        await SetStatusAsync(host, userId, UserStatus.Pending);

        var first = await ConfirmOtpAsync(host, attemptId, code);
        var second = await ConfirmOtpAsync(host, attemptId, code);

        Assert.Equal(HttpStatusCode.Unauthorized, first.StatusCode);
        Assert.False(first.Headers.Contains("Set-Cookie"));
        Assert.Equal(LoginChallengeConsumedReason.UserInactive, (await AttemptAsync(host, attemptId)).ConsumedReason);
        Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode);
    }

    // ---- mail outage ---------------------------------------------------------------------

    [Fact]
    public async Task SmtpDown_LoginIs503WithTheTicketButNoSecret_ThenResendWorks()
    {
        var healthy = new ToggleEmailSender { Down = true };
        Host host = NewHost(sender: healthy);
        string email = await SeedAsync(host);

        var login = await LoginAsync(host, email);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, login.StatusCode);
        string body = await login.Content.ReadAsStringAsync();
        Guid attemptId = JsonDocument.Parse(body).RootElement.GetProperty("attemptId").GetGuid();
        Assert.NotEqual(Guid.Empty, attemptId);
        Assert.DoesNotContain("secret", body, StringComparison.OrdinalIgnoreCase);
        Assert.False(login.Headers.Contains("Set-Cookie"));

        healthy.Down = false;
        await MoveLastSentBackAsync(host, attemptId, TimeSpan.FromSeconds(61));
        var resend = await ResendAsync(host, attemptId);

        Assert.Equal(HttpStatusCode.Accepted, resend.StatusCode);
        Assert.Equal(
            HttpStatusCode.NoContent, (await ConfirmOtpAsync(host, attemptId, healthy.Sent.Single().Secret)).StatusCode);
    }

    // ---- logs ----------------------------------------------------------------------------

    [Fact]
    public async Task Logs_NeverContainTheEmailTheCodeTheTokenOrAHash()
    {
        Host host = NewHost();
        string email = await SeedAsync(host);
        var ticket = await JsonAsync(await LoginAsync(host, email));
        Guid attemptId = ticket.GetProperty("attemptId").GetGuid();
        string code = host.Mail.Sent[0].Secret;
        await ConfirmOtpAsync(host, attemptId, WrongCode(code));
        await MoveLastSentBackAsync(host, attemptId, TimeSpan.FromSeconds(61));
        await ResendAsync(host, attemptId);
        string newCode = host.Mail.Sent[1].Secret;
        await ConfirmOtpAsync(host, attemptId, newCode);

        string all = host.Logs.All;
        Assert.Contains(AuthAuditEvents.LoginChallengeCreated, all);
        Assert.Contains(AuthAuditEvents.LoginConfirmSucceeded, all);
        Assert.Contains(AuthAuditEvents.LoginResendSucceeded, all);
        Assert.DoesNotContain(email, all);
        Assert.DoesNotContain(Password, all);
        foreach (string secret in new[] { code, newCode, WrongCode(code) })
        {
            Assert.DoesNotContain($" {secret}", all);
            Assert.DoesNotContain($"={secret}", all);
        }

        Assert.DoesNotContain("access_token", all);
        Assert.DoesNotContain("refresh_token", all);
    }

    // ---- helpers -------------------------------------------------------------------------

    private static string WrongCode(string code) => LoginTestData.WrongCode(code);

    private static StringContent Json(object body) =>
        new(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    private static Dictionary<string, string> CookieValues(HttpResponseMessage response) =>
        response.Headers.GetValues("Set-Cookie")
            .Select(header => header.Split(';')[0].Split('=', 2))
            .ToDictionary(parts => parts[0], parts => parts[1]);

    private static Task<HttpResponseMessage> LoginAsync(Host host, string email) =>
        host.Client.PostAsync("/auth/login", Json(new { email, password = Password }));

    private static Task<HttpResponseMessage> ConfirmOtpAsync(Host host, Guid attemptId, string code) =>
        host.Client.PostAsync("/auth/login/confirm", Json(new { attemptId, code }));

    private static Task<HttpResponseMessage> ResendAsync(Host host, Guid attemptId) =>
        host.Client.PostAsync("/auth/login/resend", Json(new { attemptId }));

    /// <summary>Seeds an active user, logs in, and returns the attempt id with the emailed code.</summary>
    private async Task<(Guid AttemptId, string Code)> StartLoginAsync(Host host)
    {
        string email = await SeedAsync(host);
        var login = await LoginAsync(host, email);
        Assert.Equal(HttpStatusCode.Accepted, login.StatusCode);

        return ((await JsonAsync(login)).GetProperty("attemptId").GetGuid(), host.Mail.Sent[^1].Secret);
    }

    private async Task<string> SeedAsync(Host host) => (await SeedWithIdAsync(host)).Email;

    private static async Task<(string Email, Guid UserId)> SeedWithIdAsync(Host host)
    {
        string email = $"flow-{Guid.NewGuid():N}@example.com";
        await using var scope = host.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

        var user = User.Register(email, hasher.Hash(Password), requireConfirmation: false);
        db.Users.Add(user);
        await db.SaveChangesAsync();

        return (email, user.Id);
    }

    private static async Task<LoginChallenge> AttemptAsync(Host host, Guid attemptId)
    {
        await using var scope = host.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.LoginChallenges.AsNoTracking().SingleAsync(c => c.Id == attemptId);
    }

    // The endpoint uses the real clock, so "time passes" means moving the stored send time back.
    private static async Task MoveLastSentBackAsync(Host host, Guid attemptId, TimeSpan ago)
    {
        await using var scope = host.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        DateTimeOffset moved = DateTimeOffset.UtcNow - ago;
        await db.LoginChallenges.Where(c => c.Id == attemptId)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.LastSentAt, moved));
    }

    private static async Task SetStatusAsync(Host host, Guid userId, UserStatus status)
    {
        await using var scope = host.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        User user = await db.Users.SingleAsync(u => u.Id == userId);
        user.Status = status;
        await db.SaveChangesAsync();
    }

    private sealed class ToggleEmailSender : IEmailSender
    {
        private readonly List<ConfirmationMessage> _sent = [];

        public bool Down { get; set; }

        public IReadOnlyList<ConfirmationMessage> Sent => _sent;

        public Task SendConfirmationAsync(ConfirmationMessage message, CancellationToken ct)
        {
            if (Down)
            {
                throw new InvalidOperationException("mailpit is down");
            }

            _sent.Add(message);
            return Task.CompletedTask;
        }
    }

    private sealed class LogCapture : ILoggerProvider
    {
        private readonly List<string> _lines = [];

        public string All
        {
            get { lock (_lines) { return string.Join("\n", _lines); } }
        }

        public ILogger CreateLogger(string categoryName) => new Capture(this);

        public void Dispose() { }

        private sealed class Capture(LogCapture owner) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(
                LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                lock (owner._lines)
                {
                    owner._lines.Add(formatter(state, exception));
                    if (exception is not null)
                    {
                        owner._lines.Add(exception.ToString());
                    }
                }
            }
        }
    }
}

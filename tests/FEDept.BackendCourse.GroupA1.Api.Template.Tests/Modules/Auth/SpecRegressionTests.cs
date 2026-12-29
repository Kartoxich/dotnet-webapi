using System.Buffers.Text;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Persistence;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Jwt;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth;

/// Defects found by comparing the code with the module 1 specification; needs the real database.
public class SpecRegressionTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private const string Password = "Passw0rd1234";

    private sealed class Mail : IEmailSender
    {
        public List<ConfirmationMessage> Sent { get; } = [];
        public bool Fail { get; set; }

        public Task SendConfirmationAsync(ConfirmationMessage message, CancellationToken ct)
        {
            if (Fail)
            {
                throw new InvalidOperationException($"550 <{message.Email}> unknown recipient");
            }

            lock (Sent) Sent.Add(message);
            return Task.CompletedTask;
        }
    }

    private sealed record Host(
        WebApplicationFactory<Program> App, HttpClient Client, Mail Mail, CapturingAudit Audit);

    private Host NewHost(bool defaultResendLimit = false, bool loginConfirmation = false)
    {
        var mail = new Mail();
        var audit = new CapturingAudit();
        var app = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Registration:PerMinute", "1000")
                .UseSetting("Code:PerMinute", "1000")
                .UseSetting("Login:PerMinute", "1000")
                .UseSetting("Login:EmailConfirmationEnabled", loginConfirmation.ToString())
                .UseSetting("Login:EmailConfirmationMethod", "otp")
                .UseSetting("Cors:TrustedOrigin", "http://localhost:4200")
                .ConfigureLogging(logging => logging.ClearProviders())
                .ConfigureTestServices(s =>
                {
                    s.AddSingleton<IEmailSender>(mail);
                    s.AddSingleton<IAuthAudit>(audit);
                });
            if (!defaultResendLimit)
            {
                builder.UseSetting("Resend:PerMinute", "1000");
            }
        });
        var client = app.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = false,
        });
        return new Host(app, client, mail, audit);
    }

    private static string NewEmail() => $"spec-{Guid.NewGuid():N}@example.com";

    private static Task<HttpResponseMessage> PostAsync(Host host, string path, object body)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(body) };
        request.Headers.Add("Origin", "http://localhost:4200");
        request.Headers.Add("X-CSRF-Protection", "1");
        return host.Client.SendAsync(request);
    }

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    private static async Task<(string Email, Guid AttemptId, string Secret)> RegisterAsync(
        Host host, string password = Password)
    {
        var email = NewEmail();
        var response = await PostAsync(host, "/auth/register", new { email, password });
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var attemptId = (await JsonAsync(response)).GetProperty("attemptId").GetGuid();
        return (email, attemptId, host.Mail.Sent.Single(m => m.Email == email).Secret);
    }

    private static async Task<(string Email, Guid UserId)> ActiveUserAsync(Host host, string password = Password)
    {
        var (email, attemptId, code) = await RegisterAsync(host, password);
        var response = await PostAsync(host, "/auth/register/confirm", new { attemptId, code });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (email, (await JsonAsync(response)).GetProperty("id").GetGuid());
    }

    private static async Task SqlAsync(Host host, FormattableString sql)
    {
        using var scope = host.App.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.ExecuteSqlAsync(sql);
    }

    // 1
    [Fact]
    public async Task OtpCode_SentAsMagicLinkToken_DoesNotConfirm()
    {
        var host = NewHost();
        var (_, attemptId, code) = await RegisterAsync(host);
        var token = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(code));

        var response = await PostAsync(host, "/auth/register/confirm", new { token });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var real = await PostAsync(host, "/auth/register/confirm", new { attemptId, code });
        Assert.Equal(HttpStatusCode.OK, real.StatusCode);
    }

    // 2, 11
    [Theory]
    [InlineData("/auth/register", "a\u0000@b.com")]
    [InlineData("/auth/register/resend", "a\u0000@b.com")]
    [InlineData("/auth/login", "a\u0000@b.com")]
    [InlineData("/auth/register/resend", "abc")]
    [InlineData("/auth/register", "LONG")]
    public async Task UnusableEmail_IsAValidationError(string path, string email)
    {
        if (email == "LONG")
        {
            email = string.Concat(Enumerable.Range(0, 200).Select(_ => Guid.NewGuid().ToString("N"))) + "@b.com";
        }

        var response = await PostAsync(NewHost(), path, new { email, password = Password });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // 11
    [Fact]
    public async Task PasswordLettersOutsideTheBasicPlane_AreLetters()
    {
        var response = await PostAsync(
            NewHost(), "/auth/register", new { email = NewEmail(), password = "𠜎𠜱𠝹𠱓𠜎𠜱𠝹1" });

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    }

    // 4
    [Fact]
    public async Task EmailLookup_CanUseAnIndex()
    {
        var host = NewHost();
        using var scope = host.App.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.OpenConnectionAsync();
        await db.Database.ExecuteSqlRawAsync("SET enable_seqscan = off");

        var plan = await db.Database
            .SqlQueryRaw<string>("EXPLAIN SELECT id FROM users WHERE email = 'a@b.com'")
            .ToListAsync();
        await db.Database.ExecuteSqlRawAsync("RESET enable_seqscan");

        Assert.Contains(plan, line => line.Contains("ix_users_email") || line.Contains("ux_users_email"));
    }

    // 5
    [Fact]
    public async Task ProblemBodies_CarryTheContractCode()
    {
        var host = NewHost();

        var login = await PostAsync(host, "/auth/login", new { email = NewEmail(), password = Password });
        var refresh = await PostAsync(host, "/auth/refresh", new { });
        var foreign = new HttpRequestMessage(HttpMethod.Post, "/auth/logout");
        foreign.Headers.Add("Origin", "https://evil.example");
        var csrf = await host.Client.SendAsync(foreign);

        Assert.Equal("invalid_credentials", (await JsonAsync(login)).GetProperty("code").GetString());
        Assert.Equal("invalid_session", (await JsonAsync(refresh)).GetProperty("code").GetString());
        Assert.Equal("csrf_rejected", (await JsonAsync(csrf)).GetProperty("code").GetString());
    }

    // 6
    [Fact]
    public async Task Login_With72BytePasswordPlusSuffix_IsRejected()
    {
        var host = NewHost();
        var password = "a1" + new string('x', 70);
        var (email, _) = await ActiveUserAsync(host, password);

        var response = await PostAsync(host, "/auth/login", new { email, password = password + "tail" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // 7
    [Fact]
    public async Task ConfirmingWithACodeReplacedMeanwhile_Fails()
    {
        var host = NewHost();
        var (email, attemptId, _) = await RegisterAsync(host);
        using var scope = host.App.Services.CreateScope();
        var attempts = scope.ServiceProvider.GetRequiredService<IChallengeAttempts>();
        var stale = await attempts.FindForCodeAsync(attemptId, 5, default);
        await SqlAsync(host, $"UPDATE registration_challenges SET secret_hash = '\\x00' WHERE id = {attemptId}");

        var result = await scope.ServiceProvider.GetRequiredService<IAttemptConfirmation>()
            .ConfirmAsync(stale!, ChallengeMethod.Otp, default);

        Assert.IsType<ConfirmResult.InvalidCode>(result);
    }

    // 8
    [Fact]
    public async Task EarlyResend_DoesNotBlockTheResendAfterThePause()
    {
        var host = NewHost(defaultResendLimit: true);
        var (email, attemptId, _) = await RegisterAsync(host);
        var early = await PostAsync(host, "/auth/register/resend", new { email });
        Assert.Equal(HttpStatusCode.TooManyRequests, early.StatusCode);
        await SqlAsync(host,
            $"UPDATE registration_challenges SET last_sent_at = last_sent_at - interval '2 minutes' WHERE id = {attemptId}");

        var response = await PostAsync(host, "/auth/register/resend", new { email });

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    }

    // 10
    [Fact]
    public async Task CrossOriginResponse_ExposesRetryAfter()
    {
        var response = await PostAsync(NewHost(), "/auth/login", new { email = NewEmail(), password = Password });

        Assert.True(response.Headers.TryGetValues("Access-Control-Expose-Headers", out var exposed));
        Assert.Contains("Retry-After", string.Join(",", exposed!));
    }

    // 9
    [Fact]
    public async Task Audit_FailureLimitOfAKnownUser_NamesTheUser()
    {
        var host = NewHost();
        var (email, userId) = await ActiveUserAsync(host);

        for (var i = 0; i < 6; i++)
        {
            await PostAsync(host, "/auth/login", new { email, password = "wrongpass1" });
        }

        var entry = host.Audit.Entries.Single(e => e.Event == AuthAuditEvents.LoginFailureLimited);
        Assert.Equal(userId.ToString(), entry.Fields.UserId?.ToString());
    }

    [Fact]
    public async Task Audit_RejectedRefreshOfAnInactiveUser_NamesTheUser()
    {
        var host = NewHost();
        var (_, userId) = await ActiveUserAsync(host);
        var issued = (TokenIssueResult.Issued)host.App.Services.CreateScope().ServiceProvider
            .GetRequiredService<ITokenPairIssuer>().Issue(userId);
        await SqlAsync(host, $"UPDATE users SET status = 'blocked' WHERE id = {userId}");
        var request = new HttpRequestMessage(HttpMethod.Post, "/auth/refresh");
        request.Headers.Add("Origin", "http://localhost:4200");
        request.Headers.Add("X-CSRF-Protection", "1");
        request.Headers.Add("Cookie", $"refresh_token={issued.Tokens.Refresh}");

        await host.Client.SendAsync(request);

        var entry = host.Audit.Entries.Single(e => e.Event == AuthAuditEvents.RefreshRejected);
        Assert.Equal(userId.ToString(), entry.Fields.UserId?.ToString());
    }

    [Fact]
    public async Task Audit_LoginResendAndExhaustion_AreRecordedWithTheMethod()
    {
        var host = NewHost(loginConfirmation: true);
        var (email, _) = await ActiveUserAsync(host);
        var login = await PostAsync(host, "/auth/login", new { email, password = Password });
        var attemptId = (await JsonAsync(login)).GetProperty("attemptId").GetGuid();
        await SqlAsync(host,
            $"UPDATE login_challenges SET last_sent_at = last_sent_at - interval '2 minutes' WHERE id = {attemptId}");
        await PostAsync(host, "/auth/login/resend", new { attemptId });
        var code = host.Mail.Sent.Last(m => m.Email == email).Secret;
        var wrong = code == "000000" ? "111111" : "000000";
        for (var i = 0; i < 6; i++)
        {
            await PostAsync(host, "/auth/login/confirm", new { attemptId, code = wrong });
        }

        await PostAsync(host, "/auth/login/resend", new { attemptId });

        var entries = host.Audit.Entries;
        Assert.Equal("otp", entries.Single(e => e.Event == AuthAuditEvents.LoginResendSucceeded).Fields.Method);
        var exhausted = entries.Where(e => e.Event == AuthAuditEvents.LoginConfirmAttemptsExhausted).ToList();
        Assert.All(exhausted, e => Assert.Equal("otp", e.Fields.Method));
        Assert.Contains(entries, e => e.Event == AuthAuditEvents.LoginResendRejected
                                      && e.Fields.Reason == "attempts_exhausted");
    }

    [Fact]
    public async Task Audit_EveryParallelRegistration_LeavesARecord()
    {
        var host = NewHost();
        var email = NewEmail();

        await Task.WhenAll(Enumerable.Range(0, 8)
            .Select(_ => PostAsync(host, "/auth/register", new { email, password = Password })));

        Assert.Equal(8, host.Audit.Entries.Count(e => e.Event.StartsWith("auth.register.")));
    }

    [Fact]
    public async Task Audit_MailFailure_RecordsTheRegistrationWithoutThePlaintextEmail()
    {
        var host = NewHost();
        host.Mail.Fail = true;
        var email = NewEmail();

        await PostAsync(host, "/auth/register", new { email, password = Password });

        Assert.Contains(host.Audit.Entries, e => e.Event.StartsWith("auth.register."));
        Assert.DoesNotContain(email, host.Audit.Text);
    }
}

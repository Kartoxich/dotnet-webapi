using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Persistence;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Challenges;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth;

/// Module 1 contract cases from the second review; most need the real database.
public class Module1ContractTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private const string Password = "Passw0rd1234";
    private const string Trusted = "http://localhost:4200";

    private sealed class Mail : IEmailSender
    {
        public List<ConfirmationMessage> Sent { get; } = [];
        public bool Fail { get; set; }

        public Task SendConfirmationAsync(ConfirmationMessage message, CancellationToken ct)
        {
            if (Fail) throw new InvalidOperationException("smtp down");
            lock (Sent) Sent.Add(message);
            return Task.CompletedTask;
        }
    }

    private sealed record Host(
        WebApplicationFactory<Program> App, HttpClient Client, Mail Mail, CapturingAudit Audit);

    private Host NewHost(params (string Key, string Value)[] settings)
    {
        var mail = new Mail();
        var audit = new CapturingAudit();
        var app = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Registration:PerMinute", "1000")
                .UseSetting("Code:PerMinute", "1000")
                .UseSetting("Resend:PerMinute", "1000")
                .UseSetting("Cors:TrustedOrigin", Trusted)
                .ConfigureLogging(logging => logging.ClearProviders())
                .ConfigureTestServices(s =>
                {
                    s.AddSingleton<IEmailSender>(mail);
                    s.AddSingleton<IAuthAudit>(audit);
                });
            foreach (var (key, value) in settings) builder.UseSetting(key, value);
        });
        var client = app.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = false,
        });
        return new Host(app, client, mail, audit);
    }

    private static string NewEmail() => $"contract-{Guid.NewGuid():N}@example.com";

    private static Task<HttpResponseMessage> SendAsync(
        Host host, string path, HttpContent content, string origin = Trusted)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = content };
        request.Headers.Add("Origin", origin);
        request.Headers.Add("X-CSRF-Protection", "1");
        return host.Client.SendAsync(request);
    }

    private static Task<HttpResponseMessage> PostAsync(Host host, string path, object body) =>
        SendAsync(host, path, JsonContent.Create(body));

    private static async Task<(string Email, Guid AttemptId, string Secret)> RegisterAsync(Host host)
    {
        var email = NewEmail();
        var response = await PostAsync(host, "/auth/register", new { email, password = Password });
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        return (email, body.GetProperty("attemptId").GetGuid(), host.Mail.Sent.Single(m => m.Email == email).Secret);
    }

    [Theory]
    [InlineData("a,b@example.com")]
    [InlineData("z:a@example.com")]
    [InlineData("<a@example.com")]
    [InlineData("a@example.com>")]
    [InlineData("alias(1)@example.com")]
    [InlineData("alias@example.com(2)")]
    [InlineData("\"alias\"@example.com")]
    [InlineData("a..b@example.com")]
    [InlineData(".a@example.com")]
    [InlineData("a@[127.0.0.1]")]
    public void Email_WithSyntaxAMailerRewrites_IsInvalid(string email) =>
        Assert.NotNull(EmailValidator.Validate(email));

    [Theory]
    [InlineData("a.b+tag@sub.example.com")]
    [InlineData("o'neil_{x}@example.co.uk")]
    [InlineData("юзер@xn--e1afmkfd.xn--p1ai")]
    public void Email_Ordinary_IsValid(string email) => Assert.Null(EmailValidator.Validate(email));

    [Fact]
    public async Task ParallelWrongCodes_AreComparedAtMostFiveTimes()
    {
        var host = NewHost();
        var (_, attemptId, code) = await RegisterAsync(host);
        var wrong = code == "000000" ? "111111" : "000000";

        for (var round = 0; round < 1; round++)
        {
            var responses = await Task.WhenAll(Enumerable.Range(0, 40)
                .Select(_ => PostAsync(host, "/auth/register/confirm", new { attemptId, code = wrong })));

            Assert.Equal(5, responses.Count(r => r.StatusCode == HttpStatusCode.BadRequest));
            Assert.Equal(35, responses.Count(r => r.StatusCode == HttpStatusCode.TooManyRequests));
        }
    }

    [Fact]
    public async Task WrongCodes_DoNotBurnAMagicLinkAttempt()
    {
        var host = NewHost(("Registration:Method", "magic_link"));
        var (_, attemptId, token) = await RegisterAsync(host);
        for (var i = 0; i < 6; i++)
        {
            await PostAsync(host, "/auth/register/confirm", new { attemptId, code = "000000" });
        }

        var response = await PostAsync(host, "/auth/register/confirm", new { token });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("appsettings.json")]
    [InlineData("appsettings.Development.json")]
    public void Appsettings_ShipNoCodeKey(string file)
    {
        var path = Path.Combine(Source(), "src", "FEDept.BackendCourse.GroupA1.Api.Template", file);
        // The Development file is local and git-ignored, so a fresh clone does not have it.
        if (!File.Exists(path)) return;
        using var json = JsonDocument.Parse(File.ReadAllText(path));

        var key = json.RootElement.TryGetProperty("Code", out var code) && code.TryGetProperty("Key", out var value)
            ? value.GetString()
            : null;

        Assert.True(string.IsNullOrEmpty(key));
    }

    private static string Source([CallerFilePath] string here = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "..", ".."));

    [Theory]
    [InlineData("/auth/register")]
    [InlineData("/auth/register/confirm")]
    [InlineData("/auth/register/resend")]
    public async Task DatabaseDown_Is503(string path)
    {
        var host = NewHost(("ConnectionStrings:Default",
            "Host=127.0.0.1;Port=1;Database=x;Username=x;Password=x;Timeout=2"));

        var response = await PostAsync(host, path,
            new { email = NewEmail(), password = Password, attemptId = Guid.NewGuid(), code = "000000" });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("service-unavailable", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Delivery_ForAnAlreadyActiveUser_SendsNothing()
    {
        var host = NewHost();
        var (email, attemptId, code) = await RegisterAsync(host);
        var confirmed = await PostAsync(host, "/auth/register/confirm", new { attemptId, code });
        var userId = JsonDocument.Parse(await confirmed.Content.ReadAsStringAsync())
            .RootElement.GetProperty("id").GetGuid();
        var before = host.Mail.Sent.Count;
        using var scope = host.App.Services.CreateScope();

        await scope.ServiceProvider.GetRequiredService<IChallengeDelivery>()
            .DeliverAsync(userId, email, TimeSpan.Zero, default);

        Assert.Equal(before, host.Mail.Sent.Count);
    }

    [Fact]
    public async Task Audit_ResendSuccess_NamesUserAndAttempt()
    {
        var host = NewHost();
        var (email, attemptId, _) = await RegisterAsync(host);
        using (var scope = host.App.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.ExecuteSqlAsync(
                $"UPDATE registration_challenges SET last_sent_at = last_sent_at - interval '2 minutes' WHERE id = {attemptId}");
        }

        await PostAsync(host, "/auth/register/resend", new { email });

        var entry = host.Audit.Entries.Single(e => e.Event == AuthAuditEvents.ResendSucceeded);
        Assert.NotNull(entry.Fields.UserId);
        Assert.Equal(attemptId, entry.Fields.AttemptId);
    }

    [Fact]
    public async Task Audit_MailFailureOnRegister_IsNotLoggedAsSuccess()
    {
        var host = NewHost();
        host.Mail.Fail = true;

        await PostAsync(host, "/auth/register", new { email = NewEmail(), password = Password });

        Assert.DoesNotContain(host.Audit.Entries, e => e.Event == AuthAuditEvents.RegisterSucceeded);
        Assert.Contains(host.Audit.Entries, e => e.Event == "auth.register.mail_failed" && e.Fields.UserId is not null);
    }

    [Theory]
    [InlineData("application/json", "{", HttpStatusCode.BadRequest)]
    [InlineData("text/plain", "hi", HttpStatusCode.UnsupportedMediaType)]
    public async Task Audit_UnreadableRequest_IsRecorded(string type, string body, HttpStatusCode status)
    {
        var host = NewHost();

        var response = await SendAsync(host, "/auth/register", new StringContent(body, Encoding.UTF8, type));

        Assert.Equal(status, response.StatusCode);
        Assert.Contains(host.Audit.Entries, e => e.Event == "auth.request.rejected");
    }

    [Fact]
    public async Task PlainHttp_OutsideDevelopment_IsRefused()
    {
        var host = NewHost(("environment", "Production"));
        var client = host.App.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("http://localhost"),
            AllowAutoRedirect = false,
        });

        var response = await client.PostAsJsonAsync("/auth/register", new { email = NewEmail(), password = Password });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("https-required", await response.Content.ReadAsStringAsync());
        Assert.Empty(host.Mail.Sent);
    }

    [Fact]
    public void SettingNamesFromTheSpecification_Work()
    {
        var host = NewHost(
            ("JWT_ISSUER", "spec-issuer"),
            ("LOGIN_EMAIL_CONFIRMATION_METHOD", "magic_link"));

        Assert.Equal("spec-issuer", host.App.Services.GetRequiredService<IOptions<JwtOptions>>().Value.Issuer);
        Assert.Equal("magic_link",
            host.App.Services.GetRequiredService<IOptions<LoginOptions>>().Value.EmailConfirmationMethod);
    }

    [Fact]
    public void Model_HasNoColumnsBeyondTheSpecification()
    {
        var host = NewHost();
        using var scope = host.App.Services.CreateScope();
        var model = scope.ServiceProvider.GetRequiredService<AppDbContext>().Model;

        Assert.DoesNotContain(model.GetEntityTypes().SelectMany(e => e.GetProperties()), p => p.Name == "RowVersion");
    }
}

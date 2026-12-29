using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Persistence;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;
using Microsoft.Extensions.Options;
using Npgsql;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth;

/// Module 1 defects from the third review. They use the real database and, unless replaced, the real SMTP sender.
public class Module1DefectTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private const string Password = "Passw0rd1234";

    [Fact]
    public async Task SilentMailServer_FailsFast_With503()
    {
        using var silent = new TcpListener(IPAddress.Loopback, 0);
        silent.Start();
        var (_, client, _) = NewHost(
            ("Smtp:Host", "127.0.0.1"),
            ("Smtp:Port", ((IPEndPoint)silent.LocalEndpoint).Port.ToString()),
            ("Smtp:TimeoutSeconds", "2"));
        var clock = Stopwatch.StartNew();

        var response = await PostAsync(client, "/auth/register", new { email = NewEmail(), password = Password });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.InRange(clock.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(30));
    }

    [Theory]
    [InlineData("иван{0}@пошта.укр")]
    [InlineData("ü{0}@bücher.de")]
    public async Task NonAsciiAddress_GetsItsMail(string pattern)
    {
        var (_, client, _) = NewHost();
        var email = string.Format(pattern, Guid.NewGuid().ToString("N"));

        var response = await PostAsync(client, "/auth/register", new { email, password = Password });

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    }

    [Fact]
    public async Task Register_PasswordWithNullCharacter_Is400()
    {
        var (_, client, _) = NewHost();

        var response = await PostAsync(client, "/auth/register", new { email = NewEmail(), password = "secret12\0x" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Login_PasswordRepeatedAfterNullCharacter_DoesNotSignIn()
    {
        var (_, client, _) = NewHost(("Registration:RequireConfirmation", "false"));
        var email = NewEmail();
        await PostAsync(client, "/auth/register", new { email, password = Password });

        var response = await PostAsync(client, "/auth/login", new { email, password = $"{Password}\0{Password}" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ResendTooEarly_SaysHowMuchOfThePauseIsLeft()
    {
        var (app, client, _) = NewHost();
        var email = NewEmail();
        await PostAsync(client, "/auth/register", new { email, password = Password });
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.ExecuteSqlAsync(
                $"UPDATE registration_challenges SET last_sent_at = last_sent_at - interval '50 seconds' WHERE user_id = (SELECT id FROM users WHERE email = {email})");
        }

        var response = await PostAsync(client, "/auth/register/resend", new { email });

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.InRange(response.Headers.RetryAfter!.Delta!.Value.TotalSeconds, 1, 10);
    }

    [Fact]
    public async Task Audit_ThrottledLogin_NamesTheLiveAttempt()
    {
        var (_, client, audit) = NewHost(
            ("Registration:RequireConfirmation", "false"), ("Login:EmailConfirmationEnabled", "true"));
        var email = NewEmail();
        await PostAsync(client, "/auth/register", new { email, password = Password });
        var first = await PostAsync(client, "/auth/login", new { email, password = Password });
        var attemptId = JsonDocument.Parse(await first.Content.ReadAsStringAsync())
            .RootElement.GetProperty("attemptId").GetGuid();

        await PostAsync(client, "/auth/login", new { email, password = Password });

        var entry = audit.Entries.Single(e => e.Event == AuthAuditEvents.LoginThrottled);
        Assert.Equal(attemptId, entry.Fields.AttemptId);
        Assert.Equal("otp", entry.Fields.Method);
    }

    [Fact]
    public async Task Login_AfterFiveWrongCodes_StillWaitsForThePause()
    {
        var (_, client, _) = NewHost(
            ("Registration:RequireConfirmation", "false"), ("Login:EmailConfirmationEnabled", "true"));
        var email = NewEmail();
        await PostAsync(client, "/auth/register", new { email, password = Password });
        var first = await PostAsync(client, "/auth/login", new { email, password = Password });
        var attemptId = JsonDocument.Parse(await first.Content.ReadAsStringAsync())
            .RootElement.GetProperty("attemptId").GetGuid();
        for (var i = 0; i < 5; i++)
        {
            // A one in a million chance that 000000 is the real code.
            await PostAsync(client, "/auth/login/confirm", new { attemptId, code = "000000" });
        }

        var response = await PostAsync(client, "/auth/login", new { email, password = Password });

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
    }

    [Theory]
    [InlineData("/auth/register")]
    [InlineData("/auth/register/resend")]
    public async Task MissingDatabase_Is503(string path)
    {
        var connection = new NpgsqlConnectionStringBuilder(
            Environment.GetEnvironmentVariable("ConnectionStrings__Default")) { Database = "no_such_database" };
        var (_, client, _) = NewHost(("ConnectionStrings:Default", connection.ConnectionString));

        var response = await PostAsync(client, path, new { email = NewEmail(), password = Password });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task Audit_Logout_NamesTheSignedInUser()
    {
        var (_, client, audit) = NewHost(("Registration:RequireConfirmation", "false"));
        var email = NewEmail();
        var registered = await PostAsync(client, "/auth/register", new { email, password = Password });
        var userId = JsonDocument.Parse(await registered.Content.ReadAsStringAsync())
            .RootElement.GetProperty("id").GetGuid();
        var login = await PostAsync(client, "/auth/login", new { email, password = Password });
        var access = login.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("access_token=")).Split(';')[0];

        await PostAsync(client, "/auth/logout", new { }, access);

        var entry = audit.Entries.Single(e => e.Event == AuthAuditEvents.Logout);
        Assert.Equal(userId.ToString(), entry.Fields.UserId.ToString());
    }

    [Fact]
    public async Task Audit_TakenEmail_NamesTheOwner()
    {
        var (_, client, audit) = NewHost(("Registration:RequireConfirmation", "false"));
        var email = NewEmail();
        var registered = await PostAsync(client, "/auth/register", new { email, password = Password });
        var userId = JsonDocument.Parse(await registered.Content.ReadAsStringAsync())
            .RootElement.GetProperty("id").GetGuid();

        await PostAsync(client, "/auth/register", new { email, password = Password });

        var entry = audit.Entries.Single(e => e.Event == AuthAuditEvents.RegisterEmailTaken);
        Assert.Equal(userId.ToString(), entry.Fields.UserId.ToString());
    }

    [Fact]
    public void ConsoleLog_LinesCarryUtcTime()
    {
        var options = factory.Services.GetRequiredService<IOptionsMonitor<SimpleConsoleFormatterOptions>>()
            .CurrentValue;

        Assert.StartsWith("yyyy-MM-dd", options.TimestampFormat);
        Assert.True(options.UseUtcTimestamp);
    }

    [Theory]
    [InlineData("ConfirmRequest", "anyOf")]
    [InlineData("LoginConfirmRequest", "oneOf")]
    public async Task OpenApi_ConfirmBody_AsksForTokenOrAttemptIdWithCode(string schemaName, string keyword)
    {
        var app = factory.WithWebHostBuilder(builder => builder.UseEnvironment("Development"));

        using var document = JsonDocument.Parse(await app.CreateClient().GetStringAsync("/openapi/v1.json"));
        var schema = document.RootElement.GetProperty("components").GetProperty("schemas").GetProperty(schemaName);

        Assert.False(schema.TryGetProperty("required", out _));
        var choices = schema.GetProperty(keyword).EnumerateArray()
            .Select(c => string.Join("+", c.GetProperty("required").EnumerateArray().Select(n => n.GetString()).Order()))
            .Order();
        Assert.Equal(["attemptId+code", "token"], choices);
    }

    private (WebApplicationFactory<Program> App, HttpClient Client, CapturingAudit Audit) NewHost(
        params (string Key, string Value)[] settings)
    {
        var audit = new CapturingAudit();
        var app = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Registration:PerMinute", "1000")
                .UseSetting("Resend:PerMinute", "1000")
                .UseSetting("Login:PerMinute", "1000")
                .ConfigureLogging(logging => logging.ClearProviders())
                .ConfigureTestServices(s => s.AddSingleton<IAuthAudit>(audit));
            foreach (var (key, value) in settings) builder.UseSetting(key, value);
        });
        var client = app.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = false,
        });
        return (app, client, audit);
    }

    private static string NewEmail() => $"defect-{Guid.NewGuid():N}@example.com";

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string path, object body, string? cookie = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(body) };
        request.Headers.Add("Origin", "https://localhost");
        request.Headers.Add("X-CSRF-Protection", "1");
        if (cookie is not null) request.Headers.Add("Cookie", cookie);
        return client.SendAsync(request);
    }
}

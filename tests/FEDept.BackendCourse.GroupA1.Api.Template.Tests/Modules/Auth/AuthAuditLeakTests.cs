using System.Text;
using System.Text.Json;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Persistence;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth;

/// <summary>The course rule "never log secrets" as an executable check, against the real app and real log output.</summary>
public class AuthAuditLeakTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private const string Password = "correct horse battery";
    private const string WrongPassword = "definitely the wrong one";

    [Fact]
    public async Task Logs_NeverContainEmailPasswordTokenCookieNameOrKey()
    {
        var logs = new LogSink();
        WebApplicationFactory<Program> host = factory.WithWebHostBuilder(builder =>
            builder.ConfigureLogging(logging =>
            {
                logging.ClearProviders();
                logging.AddProvider(logs);
            }));
        HttpClient client = host.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = false,
        });

        string knownEmail = $"known-{Guid.NewGuid():N}@example.com";
        string unknownEmail = $"unknown-{Guid.NewGuid():N}@example.com";
        await SeedAsync(host, knownEmail);

        HttpResponseMessage ok = await LoginAsync(client, knownEmail, Password);
        await LoginAsync(client, knownEmail, WrongPassword);
        await LoginAsync(client, unknownEmail, Password);
        await client.PostAsync("/auth/refresh", null);

        string[] cookies = ok.Headers.GetValues("Set-Cookie").ToArray();
        string all = logs.All;

        Assert.Contains(AuthAuditEvents.LoginSucceeded, all);
        Assert.Contains(AuthAuditEvents.LoginFailed, all);
        Assert.Contains(AuthAuditEvents.RefreshRejected, all);

        foreach (string forbidden in new[]
                 {
                     knownEmail, unknownEmail, Password, WrongPassword,
                     AuthCookies.AccessName, AuthCookies.RefreshName,
                     Environment.GetEnvironmentVariable("Audit__UnknownUserKey")!,
                     Environment.GetEnvironmentVariable("Jwt__AccessSecret")!,
                     Environment.GetEnvironmentVariable("Jwt__RefreshSecret")!,
                     Environment.GetEnvironmentVariable("Login__ChallengeHmacKey")!,
                 }.Concat(cookies.Select(CookieValue)))
        {
            Assert.DoesNotContain(forbidden, all);
        }
    }

    [Fact]
    public async Task UnknownEmail_IsLoggedUnderItsStablePseudonym()
    {
        var logs = new LogSink();
        WebApplicationFactory<Program> host = factory.WithWebHostBuilder(builder =>
            builder.ConfigureLogging(logging =>
            {
                logging.ClearProviders();
                logging.AddProvider(logs);
            }));
        HttpClient client = host.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        string email = $"ghost-{Guid.NewGuid():N}@example.com";

        await LoginAsync(client, email, Password);
        await LoginAsync(client, email, Password);

        AuditUserId pseudonym = host.Services.GetRequiredService<IAuthAudit>().UnknownUserId(email);
        int hits = logs.All.Split($"user={pseudonym}").Length - 1;
        Assert.Equal(2, hits);
    }

    private static string CookieValue(string setCookie) =>
        setCookie.Split(';')[0].Split('=', 2)[1];

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password) =>
        client.PostAsync("/auth/login", new StringContent(
            JsonSerializer.Serialize(new { email, password }), Encoding.UTF8, "application/json"));

    private static async Task SeedAsync(WebApplicationFactory<Program> host, string email)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

        db.Users.Add(User.Register(email, hasher.Hash(Password), requireConfirmation: false));
        await db.SaveChangesAsync();
    }

    private sealed class LogSink : ILoggerProvider
    {
        private readonly List<string> _lines = [];

        public string All
        {
            get { lock (_lines) { return string.Join("\n", _lines); } }
        }

        public ILogger CreateLogger(string categoryName) => new Capture(this);

        public void Dispose() { }

        private sealed class Capture(LogSink owner) : ILogger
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

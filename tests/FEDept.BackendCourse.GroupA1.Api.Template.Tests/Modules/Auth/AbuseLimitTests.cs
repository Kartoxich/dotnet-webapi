using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Persistence;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth;

/// Limits that only hold if parallel requests cannot slip past them; needs the real database.
public class AbuseLimitTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _app;
    private readonly HttpClient _client;

    public AbuseLimitTests(WebApplicationFactory<Program> factory)
    {
        _app = factory.WithWebHostBuilder(builder => builder
            .UseSetting("Registration:PerMinute", "100")
            .UseSetting("Resend:PerMinute", "100")
            .ConfigureLogging(logging => logging.ClearProviders())
            .ConfigureTestServices(s => s.AddSingleton<IEmailSender, NoopEmailSender>()));

        _client = _app.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });
    }

    [Fact]
    public async Task Resend_RightAfterFiveWrongCodes_StillWaitsForTheCooldown()
    {
        var (email, attemptId) = await RegisterAsync();

        for (var i = 0; i < 5; i++)
        {
            await _client.PostAsJsonAsync("/auth/register/confirm", new { attemptId, code = "000000" });
        }

        var resend = await _client.PostAsJsonAsync("/auth/register/resend", new { email });

        Assert.Equal(HttpStatusCode.TooManyRequests, resend.StatusCode);
        Assert.Equal("application/problem+json", resend.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task Resend_InParallel_SendsOnlyOnce()
    {
        var (email, attemptId) = await RegisterAsync();
        await AgeAsync(attemptId);

        var responses = await Task.WhenAll(Enumerable.Range(0, 8)
            .Select(_ => _client.PostAsJsonAsync("/auth/register/resend", new { email })));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Accepted);
        Assert.Equal(7, responses.Count(r => r.StatusCode == HttpStatusCode.TooManyRequests));
    }

    [Fact]
    public async Task Login_ParallelWrongPasswords_OnlyFiveAreChecked()
    {
        var (email, _) = await RegisterAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 20)
            .Select(_ => _client.PostAsJsonAsync("/auth/login", new { email, password = "wrongpass1" })));

        Assert.Equal(5, responses.Count(r => r.StatusCode == HttpStatusCode.Unauthorized));
        Assert.Equal(15, responses.Count(r => r.StatusCode == HttpStatusCode.TooManyRequests));
    }

    [Fact]
    public async Task Register_TakenEmail_IsAProblemDocument()
    {
        var (email, _) = await RegisterAsync();

        var again = await _client.PostAsJsonAsync("/auth/register", new { email, password = "secret12" });

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal("application/problem+json", again.Content.Headers.ContentType!.MediaType);
    }

    private async Task<(string Email, Guid AttemptId)> RegisterAsync()
    {
        var email = $"limits-{Guid.NewGuid():N}@example.com";

        var response = await _client.PostAsJsonAsync("/auth/register", new { email, password = "secret12" });
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);

        var ticket = await response.Content.ReadFromJsonAsync<JsonElement>();
        return (email, ticket.GetProperty("attemptId").GetGuid());
    }

    private async Task AgeAsync(Guid attemptId)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var past = DateTimeOffset.UtcNow.AddMinutes(-2);

        await db.RegistrationChallenges
            .Where(c => c.Id == attemptId)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.LastSentAt, past));
    }
}

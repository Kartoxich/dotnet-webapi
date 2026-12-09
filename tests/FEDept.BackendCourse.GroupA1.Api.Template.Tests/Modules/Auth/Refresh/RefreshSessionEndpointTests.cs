using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Persistence;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Refresh;

// Full login -> refresh -> logout flows. These need Postgres, like LoginEndpointTests.
public class RefreshSessionEndpointTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private const string Password = "correct horse";

    private HttpClient NewClient(int? refreshPerMinute = null) => factory
        .WithWebHostBuilder(builder =>
        {
            builder.ConfigureLogging(logging => logging.ClearProviders());
            if (refreshPerMinute is { } limit)
            {
                builder.UseSetting("Refresh:PerMinute", limit.ToString());
            }
        })
        .CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = false,
        });

    [Fact]
    public async Task Login_ThenRefreshWithTheCookie_Gets204AndAValidNewPair()
    {
        var (email, userId) = await SeedAsync();
        var client = NewClient();
        var login = await LoginAsync(client, email);

        var response = await client.SendAsync(Post("/auth/refresh", $"refresh_token={login["refresh_token"]}"));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var renewed = CookieValues(response);
        Assert.Equal(["access_token", "refresh_token"], renewed.Keys.Order());
        var jwt = factory.Services.GetRequiredService<IJwtService>();
        Assert.Equal(userId, jwt.ValidateAccess(renewed["access_token"]).UserId);
        Assert.Equal(userId, jwt.ValidateRefresh(renewed["refresh_token"]).UserId);
    }

    [Fact]
    public async Task OldRefreshToken_StillWorksAfterARefresh()
    {
        var (email, _) = await SeedAsync();
        var client = NewClient();
        string refresh = (await LoginAsync(client, email))["refresh_token"];

        var first = await client.SendAsync(Post("/auth/refresh", $"refresh_token={refresh}"));
        var second = await client.SendAsync(Post("/auth/refresh", $"refresh_token={refresh}"));

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);
    }

    [Fact]
    public async Task OnlyTheAccessCookie_Gets401()
    {
        var (email, _) = await SeedAsync();
        var client = NewClient();
        var login = await LoginAsync(client, email);

        var response = await client.SendAsync(Post("/auth/refresh", $"access_token={login["access_token"]}"));

        await AssertInvalidSessionAsync(response);
    }

    [Fact]
    public async Task AccessTokenPlacedInTheRefreshCookie_Gets401()
    {
        var (email, _) = await SeedAsync();
        var client = NewClient();
        var login = await LoginAsync(client, email);

        var response = await client.SendAsync(Post("/auth/refresh", $"refresh_token={login["access_token"]}"));

        await AssertInvalidSessionAsync(response);
    }

    [Fact]
    public async Task RefreshTokenInTheBodyOrAHeader_IsNeverRead()
    {
        var (email, _) = await SeedAsync();
        var client = NewClient();
        string refresh = (await LoginAsync(client, email))["refresh_token"];

        var inBody = Post("/auth/refresh");
        inBody.Content = new StringContent(
            JsonSerializer.Serialize(new { refresh_token = refresh }), Encoding.UTF8, "application/json");
        var inHeader = Post("/auth/refresh");
        inHeader.Headers.Add("Authorization", $"Bearer {refresh}");
        var inCustomHeader = Post("/auth/refresh");
        inCustomHeader.Headers.Add("X-Refresh-Token", refresh);

        foreach (var request in new[] { inBody, inHeader, inCustomHeader })
        {
            await AssertInvalidSessionAsync(await client.SendAsync(request));
        }
    }

    [Fact]
    public async Task UserTurnedPendingAfterLogin_RefreshGets401EvenWithAValidToken()
    {
        var (email, userId) = await SeedAsync();
        var client = NewClient();
        string refresh = (await LoginAsync(client, email))["refresh_token"];
        await SetStatusAsync(userId, UserStatus.Pending);

        var response = await client.SendAsync(Post("/auth/refresh", $"refresh_token={refresh}"));

        await AssertInvalidSessionAsync(response);
    }

    [Fact]
    public async Task DeletedUserHoldingAValidToken_Gets401()
    {
        var (email, userId) = await SeedAsync();
        var client = NewClient();
        string refresh = (await LoginAsync(client, email))["refresh_token"];
        await DeleteUserAsync(userId);

        var response = await client.SendAsync(Post("/auth/refresh", $"refresh_token={refresh}"));

        await AssertInvalidSessionAsync(response);
    }

    [Fact]
    public async Task OverTheLimit_Gets429AfterRealRefreshes()
    {
        var (email, _) = await SeedAsync();
        var client = NewClient(refreshPerMinute: 2);
        string refresh = (await LoginAsync(client, email))["refresh_token"];

        for (int i = 0; i < 2; i++)
        {
            var allowed = await client.SendAsync(Post("/auth/refresh", $"refresh_token={refresh}"));
            Assert.Equal(HttpStatusCode.NoContent, allowed.StatusCode);
        }

        var throttled = await client.SendAsync(Post("/auth/refresh", $"refresh_token={refresh}"));

        Assert.Equal(HttpStatusCode.TooManyRequests, throttled.StatusCode);
        var problem = await throttled.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(AuthErrorTypes.RefreshRateLimit, problem!.Type);
    }

    [Fact]
    public async Task Logout_ThenRefreshWithTheClearedJar_Gets401()
    {
        var (email, _) = await SeedAsync();
        var client = NewClient();
        var login = await LoginAsync(client, email);

        var logout = await client.SendAsync(Post("/auth/logout", $"access_token={login["access_token"]}"));
        // A browser drops expired cookies, so the next request carries none.
        var refresh = await client.SendAsync(Post("/auth/refresh"));

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(2, logout.Headers.GetValues("Set-Cookie").Count());
        await AssertInvalidSessionAsync(refresh);
    }

    private static async Task AssertInvalidSessionAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie"));
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(AuthErrorTypes.InvalidSession, problem!.Type);
    }

    private static HttpRequestMessage Post(string url, string? cookie = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url);
        if (cookie is not null)
        {
            request.Headers.Add("Cookie", cookie);
        }

        return request;
    }

    private static async Task<Dictionary<string, string>> LoginAsync(HttpClient client, string email)
    {
        var response = await client.PostAsync("/auth/login", new StringContent(
            JsonSerializer.Serialize(new { email, password = Password }), Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        return CookieValues(response);
    }

    private static Dictionary<string, string> CookieValues(HttpResponseMessage response) =>
        response.Headers.GetValues("Set-Cookie")
            .Select(header => header.Split(';')[0].Split('=', 2))
            .ToDictionary(parts => parts[0], parts => parts[1]);

    private async Task<(string Email, Guid UserId)> SeedAsync()
    {
        string email = $"refresh-{Guid.NewGuid():N}@example.com";
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

        var user = User.Register(email, hasher.Hash(Password), requireConfirmation: false);
        db.Users.Add(user);
        await db.SaveChangesAsync();

        return (email, user.Id);
    }

    private async Task SetStatusAsync(Guid userId, UserStatus status)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.SingleAsync(u => u.Id == userId);
        user.Status = status;
        await db.SaveChangesAsync();
    }

    private async Task DeleteUserAsync(Guid userId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Users.Where(u => u.Id == userId).ExecuteDeleteAsync();
    }
}

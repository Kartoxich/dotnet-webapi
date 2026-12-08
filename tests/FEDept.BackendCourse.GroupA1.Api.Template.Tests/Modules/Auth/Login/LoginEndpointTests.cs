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
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Login;

public class LoginEndpointTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private const string Password = "correct horse";

    private HttpClient NewClient(int? perMinute = null) => factory
        .WithWebHostBuilder(builder =>
        {
            builder.ConfigureLogging(logging => logging.ClearProviders());
            if (perMinute is { } limit)
            {
                builder.UseSetting("Login:PerMinute", limit.ToString());
            }
        })
        .CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    [Fact]
    public async Task ActiveUser_Gets204AndTwoHardenedCookies()
    {
        string email = await SeedAsync(requireConfirmation: false);

        var response = await NewClient().PostAsync("/auth/login", Body(email, Password));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var cookies = response.Headers.GetValues("Set-Cookie").ToList();
        Assert.Equal(2, cookies.Count);

        string access = Assert.Single(cookies, c => c.StartsWith("access_token="));
        AssertFlags(access, "path=/", "max-age=900");

        string refresh = Assert.Single(cookies, c => c.StartsWith("refresh_token="));
        AssertFlags(refresh, "path=/auth/refresh", "max-age=2592000");
    }

    [Fact]
    public async Task UnknownWrongPasswordAndPending_GetByteIdentical401()
    {
        string active = await SeedAsync(requireConfirmation: false);
        string pending = await SeedAsync(requireConfirmation: true);
        var client = NewClient();

        var unknown = await client.PostAsync("/auth/login", Body(NewEmail(), Password));
        var wrong = await client.PostAsync("/auth/login", Body(active, "wrong password"));
        var inactive = await client.PostAsync("/auth/login", Body(pending, Password));

        foreach (var response in new[] { unknown, wrong, inactive })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.False(response.Headers.Contains("Set-Cookie"));
        }

        string expected = await WithoutTraceIdAsync(unknown);
        Assert.Equal(expected, await WithoutTraceIdAsync(wrong));
        Assert.Equal(expected, await WithoutTraceIdAsync(inactive));
        Assert.Contains(AuthErrorTypes.InvalidCredentials, expected);
    }

    [Theory]
    [InlineData("""{"email":"not-an-email","password":"x"}""")]
    [InlineData("""{"email":"user@example.com","password":""}""")]
    [InlineData("""{}""")]
    public async Task BadBody_Gets400WithoutCookies(string json)
    {
        var response = await NewClient().PostAsync(
            "/auth/login", new StringContent(json, Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task OverTheLimit_Gets429WithLoginType()
    {
        var client = NewClient(perMinute: 2);
        string body = JsonSerializer.Serialize(new { email = NewEmail(), password = Password });

        for (int i = 0; i < 2; i++)
        {
            var allowed = await client.PostAsync(
                "/auth/login", new StringContent(body, Encoding.UTF8, "application/json"));
            Assert.Equal(HttpStatusCode.Unauthorized, allowed.StatusCode);
        }

        var throttled = await client.PostAsync(
            "/auth/login", new StringContent(body, Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.TooManyRequests, throttled.StatusCode);
        var problem = await throttled.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(AuthErrorTypes.LoginRateLimit, problem!.Type);
    }

    private static void AssertFlags(string cookie, params string[] expected)
    {
        string lower = cookie.ToLowerInvariant();

        foreach (string flag in new[] { "httponly", "secure", "samesite=strict" }.Concat(expected))
        {
            Assert.Contains(flag, lower);
        }

        Assert.DoesNotContain("domain=", lower);
    }

    private static async Task<string> WithoutTraceIdAsync(HttpResponseMessage response)
    {
        var fields = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(
            await response.Content.ReadAsStringAsync())!;
        fields.Remove("traceId");

        return JsonSerializer.Serialize(fields.OrderBy(f => f.Key).ToDictionary(f => f.Key, f => f.Value));
    }

    private static string NewEmail() => $"login-{Guid.NewGuid():N}@example.com";

    private async Task<string> SeedAsync(bool requireConfirmation)
    {
        string email = NewEmail();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

        db.Users.Add(User.Register(email, hasher.Hash(Password), requireConfirmation));
        await db.SaveChangesAsync();

        return email;
    }

    private static StringContent Body(string email, string password) => new(
        JsonSerializer.Serialize(new { email, password }), Encoding.UTF8, "application/json");
}

using System.Net;
using System.Net.Http.Json;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Refresh;

// Paths that never reach the database, so they run without Postgres.
public class RefreshLogoutEndpointTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private HttpClient NewClient(int? refreshPerMinute = null) => factory
        .WithWebHostBuilder(builder =>
        {
            builder.ConfigureLogging(logging => logging.ClearProviders());
            if (refreshPerMinute is { } limit)
            {
                builder.UseSetting("Refresh:PerMinute", limit.ToString());
            }
        })
        .CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    private static HttpRequestMessage Post(string url, string? cookie = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url);
        if (cookie is not null)
        {
            request.Headers.Add("Cookie", cookie);
        }

        return request;
    }

    [Theory]
    [InlineData(null)]
    [InlineData("refresh_token=garbage")]
    public async Task Refresh_MissingOrGarbageCookie_Gets401WithNoCookies(string? cookie)
    {
        var response = await NewClient().SendAsync(Post("/auth/refresh", cookie));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie"));
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(AuthErrorTypes.InvalidSession, problem!.Type);
    }

    [Fact]
    public async Task Refresh_OverTheLimit_Gets429WithRefreshType()
    {
        var client = NewClient(refreshPerMinute: 2);

        for (int i = 0; i < 2; i++)
        {
            var allowed = await client.SendAsync(Post("/auth/refresh"));
            Assert.Equal(HttpStatusCode.Unauthorized, allowed.StatusCode);
        }

        var throttled = await client.SendAsync(Post("/auth/refresh"));

        Assert.Equal(HttpStatusCode.TooManyRequests, throttled.StatusCode);
        var problem = await throttled.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(AuthErrorTypes.RefreshRateLimit, problem!.Type);
    }

    [Fact]
    public async Task Logout_WithoutAnyCookie_Gets204AndClearsBoth()
    {
        var response = await NewClient().SendAsync(Post("/auth/logout"));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var cookies = response.Headers.GetValues("Set-Cookie").ToList();
        Assert.Equal(2, cookies.Count);
        Assert.Contains(cookies, c => c.StartsWith("access_token=") && c.Contains("path=/", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(cookies, c => c.StartsWith("refresh_token=") && c.Contains("path=/auth/refresh", StringComparison.OrdinalIgnoreCase));
        Assert.All(cookies, c => Assert.Contains("1970", c));
    }
}

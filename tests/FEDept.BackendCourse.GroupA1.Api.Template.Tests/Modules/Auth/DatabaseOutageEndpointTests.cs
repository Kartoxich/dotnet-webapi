using System.Net;
using System.Net.Http.Json;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth;

/// <summary>When the user store is down the real endpoints answer a neutral 503, never a 500 and never details.</summary>
public class DatabaseOutageEndpointTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private const string Secret = "db-password-marker";

    private HttpClient DownClient() => factory
        .WithWebHostBuilder(builder =>
        {
            builder.ConfigureLogging(logging => logging.ClearProviders());
            builder.ConfigureTestServices(services =>
            {
                services.AddScoped<IUserCredentialsRepository, DownRepository>();
                services.AddScoped<IUserStatusRepository, DownRepository>();
            });
        })
        .CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = false,
        });

    [Fact]
    public async Task Login_WhenTheUserStoreIsDown_Is503ServiceUnavailable()
    {
        var response = await DownClient().PostAsJsonAsync(
            "/auth/login", new { email = "user@example.com", password = "correct horse" });

        await AssertNeutral503(response);
    }

    [Fact]
    public async Task Refresh_WhenTheUserStoreIsDown_Is503ServiceUnavailable()
    {
        var client = DownClient();
        string refresh = factory.Services.GetRequiredService<IJwtService>().IssueRefresh(Guid.NewGuid());
        var request = new HttpRequestMessage(HttpMethod.Post, "/auth/refresh");
        request.Headers.Add("Cookie", $"refresh_token={refresh}");

        var response = await client.SendAsync(request);

        await AssertNeutral503(response);
        Assert.False(response.Headers.Contains("Set-Cookie"));
    }

    private static async Task AssertNeutral503(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        string body = await response.Content.ReadAsStringAsync();
        Assert.Contains(AuthErrorTypes.ServiceUnavailable, body);
        Assert.DoesNotContain(Secret, body);
        Assert.DoesNotContain("Exception", body);
    }

    private sealed class DownRepository : IUserCredentialsRepository, IUserStatusRepository
    {
        public Task<LoginUser?> FindByEmailAsync(string normalizedEmail, CancellationToken ct) =>
            throw new InvalidOperationException(Secret);

        public Task<UserStatus?> FindStatusByIdAsync(Guid userId, CancellationToken ct) =>
            throw new InvalidOperationException(Secret);
    }
}

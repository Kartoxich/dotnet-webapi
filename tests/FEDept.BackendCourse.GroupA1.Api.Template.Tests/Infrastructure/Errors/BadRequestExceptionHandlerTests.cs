using System.Net;
using System.Text;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Infrastructure.Errors;

/// <summary>
/// Requests the binder cannot even parse never reach a handler. They must be a client error
/// (4xx problem document), not a 500, and must not echo the submitted text back.
/// </summary>
public class BadRequestExceptionHandlerTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private const string Marker = "s3cr3t-marker-value";

    public static TheoryData<string> PostEndpoints() => new()
    {
        "/auth/register",
        "/auth/register/confirm",
        "/auth/register/resend",
        "/auth/login",
        "/auth/login/confirm",
        "/auth/login/resend",
    };

    // Fresh host per call so rate limit counters from other requests never decide the outcome.
    private HttpClient Client() => factory
        .WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Registration:PerMinute"] = "1000",
                ["Login:PerMinute"] = "1000",
                ["Code:PerMinute"] = "1000",
                ["Resend:PerMinute"] = "1000",
            })))
        .CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    private static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");

    [Theory]
    [MemberData(nameof(PostEndpoints))]
    public async Task BrokenJson_Is400Problem_NotServerError(string path)
    {
        var response = await Client().PostAsync(path, Json($"{{\"email\":\"{Marker}"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.DoesNotContain(Marker, await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/auth/register/confirm")]
    [InlineData("/auth/register/resend")]
    [InlineData("/auth/login/confirm")]
    [InlineData("/auth/login/resend")]
    public async Task AttemptIdThatIsNotAGuid_Is400Problem_NotServerError(string path)
    {
        var response = await Client().PostAsync(path, Json($"{{\"attemptId\":\"{Marker}\",\"code\":\"123456\"}}"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.DoesNotContain(Marker, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task NonJsonContentType_Is415()
    {
        var response = await Client().PostAsync("/auth/login", new StringContent("x", Encoding.UTF8, "text/plain"));

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
    }
}

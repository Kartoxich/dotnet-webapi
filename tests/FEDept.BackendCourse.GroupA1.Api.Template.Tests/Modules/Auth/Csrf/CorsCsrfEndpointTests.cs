using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Csrf;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Csrf;

/// <summary>Real pipeline: CORS, CSRF and the cookie attributes together. Needs no DB (all requests stop before it or are logout).</summary>
public class CorsCsrfEndpointTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private const string Trusted = "https://app.example.com";

    private static readonly string[] PostPaths =
    [
        "/auth/login", "/auth/logout", "/auth/register", "/auth/refresh",
        "/auth/login/confirm", "/auth/login/resend", "/auth/register/confirm", "/auth/register/resend",
    ];

    public static TheoryData<string> Posts => new(PostPaths);

    private HttpClient Client(bool crossOrigin) => factory
        .WithWebHostBuilder(b => b.ConfigureAppConfiguration((_, config) =>
        {
            var values = new Dictionary<string, string?>
            {
                ["Registration:PerMinute"] = "1000",
                ["Login:PerMinute"] = "1000",
                ["Code:PerMinute"] = "1000",
                ["Resend:PerMinute"] = "1000",
            };
            if (crossOrigin)
            {
                values["Cors:TrustedOrigin"] = Trusted;
                values["Cors:CrossSite"] = "true";
            }

            config.AddInMemoryCollection(values);
        }))
        .CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = false,
        });

    private static HttpRequestMessage Post(string path, string? origin, string? header = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path);
        if (origin is not null)
        {
            request.Headers.Add("Origin", origin);
        }

        if (header is not null)
        {
            request.Headers.Add(CsrfMiddleware.HeaderName, header);
        }

        return request;
    }

    [Theory]
    [MemberData(nameof(Posts))]
    public async Task SameOrigin_ForeignOrigin_Is403OnEveryAuthPost(string path)
    {
        var response = await Client(false).SendAsync(Post(path, "http://evil.test"));

        Assert.Equal(System.Net.HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("urn:fedept:auth:csrf-rejected", await response.Content.ReadAsStringAsync());
        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task SameOrigin_OwnOrigin_Logout_Passes()
    {
        var response = await Client(false).SendAsync(Post("/auth/logout", "https://localhost"));

        Assert.Equal(System.Net.HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task SameOrigin_NoOrigin_Logout_PassesWithStrictCookies()
    {
        var response = await Client(false).SendAsync(Post("/auth/logout", null));

        Assert.Equal(System.Net.HttpStatusCode.NoContent, response.StatusCode);
        foreach (var cookie in response.Headers.GetValues("Set-Cookie"))
        {
            Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task SameOrigin_Get_WithForeignOrigin_IsUntouched()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/health");
        request.Headers.Add("Origin", "http://evil.test");

        var response = await Client(false).SendAsync(request);

        Assert.NotEqual(System.Net.HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(Posts))]
    public async Task CrossOrigin_MissingHeader_Is403OnEveryAuthPost(string path)
    {
        var response = await Client(true).SendAsync(Post(path, Trusted));

        Assert.Equal(System.Net.HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task CrossOrigin_TrustedOriginAndHeader_Logout_PassesWithSameSiteNone()
    {
        var response = await Client(true).SendAsync(Post("/auth/logout", Trusted, "1"));

        Assert.Equal(System.Net.HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(Trusted, response.Headers.GetValues("Access-Control-Allow-Origin").Single());
        Assert.Equal("true", response.Headers.GetValues("Access-Control-Allow-Credentials").Single());
        foreach (var cookie in response.Headers.GetValues("Set-Cookie"))
        {
            Assert.Contains("samesite=none", cookie, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task CrossOrigin_NoOrigin_Is403() =>
        Assert.Equal(
            System.Net.HttpStatusCode.Forbidden,
            (await Client(true).SendAsync(Post("/auth/logout", null, "1"))).StatusCode);

    [Fact]
    public async Task CrossOrigin_SiblingSubdomain_Is403() =>
        Assert.Equal(
            System.Net.HttpStatusCode.Forbidden,
            (await Client(true).SendAsync(Post("/auth/logout", "https://evil.example.com", "1"))).StatusCode);

    private static HttpRequestMessage Preflight(string origin)
    {
        var request = new HttpRequestMessage(HttpMethod.Options, "/auth/login");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", $"content-type,{CsrfMiddleware.HeaderName}");
        return request;
    }

    [Fact]
    public async Task Preflight_FromTrustedOrigin_AllowsCredentialsAndTheCsrfHeader()
    {
        var response = await Client(true).SendAsync(Preflight(Trusted));

        Assert.True(response.IsSuccessStatusCode);
        Assert.Equal(Trusted, response.Headers.GetValues("Access-Control-Allow-Origin").Single());
        Assert.Equal("true", response.Headers.GetValues("Access-Control-Allow-Credentials").Single());
        Assert.Contains(CsrfMiddleware.HeaderName, string.Join(",", response.Headers.GetValues("Access-Control-Allow-Headers")),
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Preflight_FromAnotherOrigin_GetsNoCorsHeaders()
    {
        var response = await Client(true).SendAsync(Preflight("https://evil.test"));

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
        Assert.False(response.Headers.Contains("Access-Control-Allow-Credentials"));
    }

    [Fact]
    public async Task SameOriginMode_HasNoCorsPolicyAtAll()
    {
        var response = await Client(false).SendAsync(Preflight(Trusted));

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }
}

using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Csrf;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Csrf;

public class CsrfMiddlewareTests
{
    private const string Trusted = "https://app.example.com";
    private const string Own = "https://api.example.com";

    private readonly CapturingAudit _audit = new();

    private async Task<(bool Reached, DefaultHttpContext Context)> Send(
        string method, string? origin, string? header, string? trusted)
    {
        var context = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection().AddLogging().BuildServiceProvider(),
        };
        context.Request.Method = method;
        context.Request.Scheme = "https";
        context.Request.Host = new HostString("api.example.com");
        context.Response.Body = new MemoryStream();
        if (origin is not null)
        {
            context.Request.Headers.Origin = origin;
        }

        if (header is not null)
        {
            context.Request.Headers[CsrfMiddleware.HeaderName] = header;
        }

        bool reached = false;
        var middleware = new CsrfMiddleware(
            _ => { reached = true; return Task.CompletedTask; },
            MsOptions.Create(new CorsOptions { TrustedOrigin = trusted, CrossSite = trusted is not null }),
            _audit);

        await middleware.InvokeAsync(context);
        return (reached, context);
    }

    private void AssertRejected((bool Reached, DefaultHttpContext Context) r, string reason)
    {
        Assert.False(r.Reached);
        Assert.Equal(403, r.Context.Response.StatusCode);
        Assert.Equal("application/problem+json", r.Context.Response.ContentType);
        r.Context.Response.Body.Position = 0;
        Assert.Contains(AuthErrorTypes.CsrfRejected, new StreamReader(r.Context.Response.Body).ReadToEnd());

        var entry = Assert.Single(_audit.Entries);
        Assert.Equal(AuthAuditEvents.CsrfRejected, entry.Event);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal(reason, entry.Fields.Reason);
    }

    // same-origin mode

    [Fact]
    public async Task SameOrigin_NoOrigin_Passes() =>
        Assert.True((await Send("POST", null, null, null)).Reached);

    [Fact]
    public async Task SameOrigin_MatchingOrigin_Passes() =>
        Assert.True((await Send("POST", Own, null, null)).Reached);

    [Fact]
    public async Task SameOrigin_ForeignOrigin_IsRejected() =>
        AssertRejected(await Send("POST", "http://evil.test", null, null), CsrfMiddleware.OriginReason);

    [Fact]
    public async Task SameOrigin_DifferentSchemeOrPort_IsRejected()
    {
        AssertRejected(await Send("POST", "http://api.example.com", null, null), CsrfMiddleware.OriginReason);
    }

    // cross-origin mode

    [Fact]
    public async Task CrossOrigin_TrustedOriginAndHeader_Passes() =>
        Assert.True((await Send("POST", Trusted, "1", Trusted)).Reached);

    [Fact]
    public async Task CrossOrigin_MissingHeader_IsRejectedAsHeader() =>
        AssertRejected(await Send("POST", Trusted, null, Trusted), CsrfMiddleware.HeaderReason);

    [Fact]
    public async Task CrossOrigin_HeaderZero_IsRejectedAsHeader() =>
        AssertRejected(await Send("POST", Trusted, "0", Trusted), CsrfMiddleware.HeaderReason);

    [Fact]
    public async Task CrossOrigin_MissingOrigin_IsRejectedAsOrigin() =>
        AssertRejected(await Send("POST", null, "1", Trusted), CsrfMiddleware.OriginReason);

    [Fact]
    public async Task CrossOrigin_DifferentOrigin_IsRejectedAsOrigin() =>
        AssertRejected(await Send("POST", "https://evil.test", "1", Trusted), CsrfMiddleware.OriginReason);

    [Fact]
    public async Task CrossOrigin_SiblingSubdomain_IsRejected() =>
        AssertRejected(await Send("POST", "https://evil.example.com", "1", Trusted), CsrfMiddleware.OriginReason);

    [Fact]
    public async Task CrossOrigin_OwnOriginIsNotTrusted() =>
        AssertRejected(await Send("POST", Own, "1", Trusted), CsrfMiddleware.OriginReason);

    // safe methods, every unsafe method

    [Theory]
    [InlineData("GET")]
    [InlineData("HEAD")]
    [InlineData("OPTIONS")]
    public async Task SafeMethods_PassEvenWithForeignOrigin(string method)
    {
        Assert.True((await Send(method, "http://evil.test", null, null)).Reached);
        Assert.True((await Send(method, "http://evil.test", null, Trusted)).Reached);
        Assert.Empty(_audit.Entries);
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("PATCH")]
    [InlineData("DELETE")]
    public async Task UnsafeMethods_AreChecked(string method) =>
        AssertRejected(await Send(method, "http://evil.test", null, null), CsrfMiddleware.OriginReason);

    [Fact]
    public async Task Audit_NeverContainsTheOrigin()
    {
        await Send("POST", "http://evil-marker.test", null, null);
        await Send("POST", "https://evil-marker.test", "1", Trusted);

        Assert.DoesNotContain("evil-marker", _audit.Text);
        Assert.DoesNotContain("example.com", _audit.Text);
    }
}

using System.Net;
using System.Text.Json;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Jwt;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Session;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Session;

public class SessionAuthenticationHandlerTests
{
    private const string Guarded = "/guarded";
    private const string Public = "/public";

    private readonly Guid _userId = Guid.NewGuid();
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly JwtService _jwt;

    public SessionAuthenticationHandlerTests() => _jwt = TestJwt.Create(_time);

    [Fact]
    public async Task ValidAccessCookie_ReachesTheEndpointWithOnlyTheSubjectClaim()
    {
        var audit = new CapturingAudit();

        using var response = await Send(
            Guarded, _jwt.IssueAccess(_userId), new FakeStatuses(UserStatus.Active), audit);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal($"sub={_userId}", await response.Content.ReadAsStringAsync());
        Assert.Empty(audit.Text);
    }

    [Fact]
    public async Task MissingCookie_Gets401()
    {
        using var response = await Send(Guarded, null, new FakeStatuses(UserStatus.Active));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task RefreshTokenInAccessCookie_Gets401()
    {
        using var response = await Send(
            Guarded, _jwt.IssueRefresh(_userId), new FakeStatuses(UserStatus.Active));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ExpiredToken_Gets401()
    {
        string token = _jwt.IssueAccess(_userId);
        _time.Advance(JwtService.AccessLifetime + TimeSpan.FromMinutes(5));

        using var response = await Send(Guarded, token, new FakeStatuses(UserStatus.Active));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task TokenInAuthorizationHeaderOnly_Gets401()
    {
        using var response = await Send(
            Guarded, null, new FakeStatuses(UserStatus.Active),
            configure: request => request.Headers.Add("Authorization", $"Bearer {_jwt.IssueAccess(_userId)}"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(UserStatus.Pending)]
    [InlineData(null)]
    public async Task InactiveOrUnknownUser_GetsTheSameBodyAsAMissingToken(UserStatus? status)
    {
        using var missing = await Send(Guarded, null, new FakeStatuses(UserStatus.Active));
        using var inactive = await Send(Guarded, _jwt.IssueAccess(_userId), new FakeStatuses(status));

        Assert.Equal(HttpStatusCode.Unauthorized, inactive.StatusCode);
        Assert.Equal(await BodyWithoutTrace(missing), await BodyWithoutTrace(inactive));
    }

    [Fact]
    public async Task RejectedRequest_DoesNotClearCookies()
    {
        using var response = await Send(Guarded, null, new FakeStatuses(UserStatus.Active));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task DatabaseDown_Gets503()
    {
        using var response = await Send(
            Guarded, _jwt.IssueAccess(_userId), new FakeStatuses(new InvalidOperationException("db down")));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task Logs_RejectionAndOutage_WithoutTheToken()
    {
        string token = _jwt.IssueAccess(_userId);
        var rejectedLog = new CapturingAudit();
        var outageLog = new CapturingAudit();

        using var rejected = await Send(Guarded, token, new FakeStatuses(UserStatus.Pending), rejectedLog);
        using var outage = await Send(
            Guarded, token, new FakeStatuses(new InvalidOperationException("db down")), outageLog);

        Assert.Contains(AuthAuditEvents.AccessRejected, rejectedLog.Text);
        Assert.Contains(_userId.ToString(), rejectedLog.Text);
        Assert.Contains(AuthAuditEvents.AccessUnavailable, outageLog.Text);
        Assert.DoesNotContain(token, rejectedLog.Text);
        Assert.DoesNotContain(token, outageLog.Text);
    }

    [Fact]
    public async Task PublicEndpoint_DatabaseDown_Gets200AndLogsNothing()
    {
        var audit = new CapturingAudit();

        using var response = await Send(
            Public, _jwt.IssueAccess(_userId), new FakeStatuses(new InvalidOperationException("db down")), audit);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(audit.Text);
    }

    /// <summary>Sends one request to a small app with a protected and a public endpoint.</summary>
    private async Task<HttpResponseMessage> Send(
        string path,
        string? cookie,
        IUserStatusRepository users,
        IAuthAudit? audit = null,
        Action<HttpRequestMessage>? configure = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services
            .AddProblemDetails()
            .AddSingleton<IJwtService>(_jwt)
            .AddSingleton(users)
            .AddSingleton(audit ?? new CapturingAudit())
            .AddScoped<SessionVerifier>()
            .AddAuthorization()
            .AddAuthentication("session")
            .AddScheme<AuthenticationSchemeOptions, SessionAuthenticationHandler>("session", null);

        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapGet(Guarded, (HttpContext http) =>
                string.Join(";", http.User.Claims.Select(c => $"{c.Type}={c.Value}")))
            .RequireAuthorization();
        app.MapGet(Public, () => "ok").AllowAnonymous();
        await app.StartAsync();

        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (cookie is not null)
        {
            request.Headers.Add("Cookie", $"{AuthCookies.AccessName}={cookie}");
        }
        configure?.Invoke(request);

        using var client = app.GetTestClient();
        return await client.SendAsync(request);
    }

    private static async Task<string> BodyWithoutTrace(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return string.Join("|", doc.RootElement.EnumerateObject()
            .Where(p => p.Name != "traceId")
            .Select(p => $"{p.Name}={p.Value}"));
    }
}

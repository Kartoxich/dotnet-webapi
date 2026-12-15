using System.Text.Json;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Jwt;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Session;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Session;

public class SessionEndpointFilterTests
{
    private static readonly object NextResult = new();

    private readonly Guid _userId = Guid.NewGuid();
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly JwtService _jwt;

    public SessionEndpointFilterTests() => _jwt = TestJwt.Create(_time);

    [Fact]
    public async Task ValidAccessCookie_CallsNextAndSetsOnlyTheSubjectClaim()
    {
        var run = await Run(_jwt.IssueAccess(_userId), new FakeStatuses(UserStatus.Active));

        Assert.Same(NextResult, run.Result);
        Assert.True(run.NextCalled);
        var claim = Assert.Single(run.Http.User.Claims);
        Assert.Equal("sub", claim.Type);
        Assert.Equal(_userId.ToString(), claim.Value);
    }

    [Fact]
    public async Task MissingCookie_Gets401AndNextIsNotCalled()
    {
        var run = await Run(null, new FakeStatuses(UserStatus.Active));

        Assert.False(run.NextCalled);
        Assert.Equal(401, await StatusOf(run));
    }

    [Fact]
    public async Task RefreshTokenInAccessCookie_Gets401()
    {
        var run = await Run(_jwt.IssueRefresh(_userId), new FakeStatuses(UserStatus.Active));

        Assert.False(run.NextCalled);
        Assert.Equal(401, await StatusOf(run));
    }

    [Fact]
    public async Task ExpiredToken_Gets401()
    {
        string token = _jwt.IssueAccess(_userId);
        _time.Advance(JwtService.AccessLifetime + TimeSpan.FromMinutes(5));

        var run = await Run(token, new FakeStatuses(UserStatus.Active));

        Assert.False(run.NextCalled);
        Assert.Equal(401, await StatusOf(run));
    }

    [Fact]
    public async Task TokenInAuthorizationHeaderOnly_Gets401()
    {
        var run = await Run(null, new FakeStatuses(UserStatus.Active),
            http => http.Request.Headers.Authorization = $"Bearer {_jwt.IssueAccess(_userId)}");

        Assert.False(run.NextCalled);
        Assert.Equal(401, await StatusOf(run));
    }

    [Theory]
    [InlineData(UserStatus.Pending)]
    [InlineData(null)]
    public async Task InactiveOrUnknownUser_GetsTheSameBodyAsAMissingToken(UserStatus? status)
    {
        var missing = await Run(null, new FakeStatuses(UserStatus.Active));
        var inactive = await Run(_jwt.IssueAccess(_userId), new FakeStatuses(status));

        Assert.False(inactive.NextCalled);
        Assert.Equal(await BodyWithoutTrace(missing), await BodyWithoutTrace(inactive));
    }

    [Fact]
    public async Task RejectedRequest_DoesNotClearCookies()
    {
        var run = await Run(null, new FakeStatuses(UserStatus.Active));
        await StatusOf(run);

        Assert.False(run.Http.Response.Headers.ContainsKey("Set-Cookie"));
    }

    [Fact]
    public async Task DatabaseDown_Gets503AndNextIsNotCalled()
    {
        var run = await Run(_jwt.IssueAccess(_userId), new FakeStatuses(new InvalidOperationException("db down")));

        Assert.False(run.NextCalled);
        Assert.Equal(503, await StatusOf(run));
    }

    [Fact]
    public async Task Logs_RejectionAndOutage_WithoutTokenOrUserId()
    {
        string token = _jwt.IssueAccess(_userId);
        var rejectedLog = new CapturingLogger();
        var outageLog = new CapturingLogger();

        await Run(token, new FakeStatuses(UserStatus.Pending), logger: rejectedLog);
        await Run(token, new FakeStatuses(new InvalidOperationException("db down")), logger: outageLog);

        Assert.Contains(AuthAuditEvents.AccessRejected, rejectedLog.Text);
        Assert.Contains(AuthAuditEvents.AccessUnavailable, outageLog.Text);
        foreach (string text in new[] { rejectedLog.Text, outageLog.Text })
        {
            Assert.DoesNotContain(token, text);
            Assert.DoesNotContain(_userId.ToString(), text);
        }
    }

    [Fact]
    public async Task RequireSession_WiredOnARealEndpoint_ResolvesFilterAndGuardsIt()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services
            .AddSingleton<IJwtService>(_jwt)
            .AddSingleton<IUserStatusRepository>(new FakeStatuses(UserStatus.Active))
            .AddScoped<SessionVerifier>();
        await using var app = builder.Build();
        app.MapGet("/guarded", (HttpContext http) => http.User.FindFirst("sub")!.Value).RequireSession();
        await app.StartAsync();
        using var client = app.GetTestClient();

        var anonymous = await client.GetAsync("/guarded");
        var request = new HttpRequestMessage(HttpMethod.Get, "/guarded");
        request.Headers.Add("Cookie", $"{AuthCookies.AccessName}={_jwt.IssueAccess(_userId)}");
        var authenticated = await client.SendAsync(request);

        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.OK, authenticated.StatusCode);
        Assert.Equal(_userId.ToString(), await authenticated.Content.ReadAsStringAsync());
    }

    private async Task<FilterRun> Run(
        string? cookie,
        IUserStatusRepository users,
        Action<HttpContext>? configure = null,
        ILogger<SessionEndpointFilter>? logger = null)
    {
        var http = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider(),
        };
        http.Response.Body = new MemoryStream();
        if (cookie is not null)
        {
            http.Request.Headers.Cookie = $"{AuthCookies.AccessName}={cookie}";
        }
        configure?.Invoke(http);

        var filter = new SessionEndpointFilter(
            new SessionVerifier(_jwt, users), logger ?? NullLogger<SessionEndpointFilter>.Instance);
        bool nextCalled = false;

        object? result = await filter.InvokeAsync(
            new DefaultEndpointFilterInvocationContext(http),
            _ =>
            {
                nextCalled = true;
                return ValueTask.FromResult<object?>(NextResult);
            });

        return new FilterRun(http, result, nextCalled);
    }

    private static async Task<int> StatusOf(FilterRun run)
    {
        await ((IResult)run.Result!).ExecuteAsync(run.Http);
        return run.Http.Response.StatusCode;
    }

    private static async Task<string> BodyWithoutTrace(FilterRun run)
    {
        await StatusOf(run);
        run.Http.Response.Body.Position = 0;
        using var doc = await JsonDocument.ParseAsync(run.Http.Response.Body);
        return string.Join("|", doc.RootElement.EnumerateObject()
            .Where(p => p.Name != "traceId")
            .Select(p => $"{p.Name}={p.Value}"));
    }

    private sealed record FilterRun(HttpContext Http, object? Result, bool NextCalled);

    private sealed class CapturingLogger : ILogger<SessionEndpointFilter>
    {
        private readonly List<string> _lines = [];

        public string Text => string.Join("\n", _lines);

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            _lines.Add(formatter(state, exception) + exception);
    }
}

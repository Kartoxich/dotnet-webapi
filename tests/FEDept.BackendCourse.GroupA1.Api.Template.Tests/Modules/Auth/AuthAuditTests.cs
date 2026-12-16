using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth;

public class AuthAuditTests
{
    private const string Email = "someone@example.com";

    private static AuthAudit Create(string key = "audit-key-0123456789abcdef-0123456789") =>
        new(NullLogger<AuthAudit>.Instance, new HttpContextAccessor(),
            Options.Create(new AuditOptions { UnknownUserKey = key }));

    [Fact]
    public void UnknownUserId_IsStableForTheSameEmail()
    {
        AuthAudit audit = Create();

        Assert.Equal(audit.UnknownUserId(Email), audit.UnknownUserId(Email));
    }

    [Fact]
    public void UnknownUserId_DiffersPerEmail()
    {
        AuthAudit audit = Create();

        Assert.NotEqual(audit.UnknownUserId(Email), audit.UnknownUserId("other@example.com"));
    }

    [Fact]
    public void UnknownUserId_DependsOnTheKey()
    {
        Assert.NotEqual(
            Create("key-one-0123456789abcdef-0123456789").UnknownUserId(Email),
            Create("key-two-0123456789abcdef-0123456789").UnknownUserId(Email));
    }

    [Fact]
    public void UnknownUserId_Is32LowerHexCharsAndHidesTheEmail()
    {
        string id = Create().UnknownUserId(Email).Value;

        Assert.Matches("^[0-9a-f]{32}$", id);
        Assert.DoesNotContain("someone", id);
    }

    [Fact]
    public void Write_RendersEventAndEveryField()
    {
        var sink = new SinkLogger();
        var audit = new AuthAudit(
            sink, new HttpContextAccessor { HttpContext = new DefaultHttpContext { TraceIdentifier = "req-1" } },
            Options.Create(new AuditOptions { UnknownUserKey = new string('k', 32) }));
        Guid user = Guid.NewGuid(), attempt = Guid.NewGuid();

        audit.Write(
            LogLevel.Warning, AuthAuditEvents.LoginFailed,
            new AuditFields(user, Method: "otp", AttemptId: attempt, Result: "denied", Reason: "bad_password"));

        Assert.Equal(LogLevel.Warning, sink.Level);
        Assert.Equal(
            $"{AuthAuditEvents.LoginFailed} user={user} method=otp attempt={attempt} result=denied reason=bad_password request=req-1",
            sink.Message);
    }

    [Fact]
    public void Write_KeepsTheExceptionForStackTraces()
    {
        var sink = new SinkLogger();
        var audit = new AuthAudit(
            sink, new HttpContextAccessor(), Options.Create(new AuditOptions { UnknownUserKey = new string('k', 32) }));
        var error = new InvalidOperationException("boom");

        audit.Write(LogLevel.Error, AuthAuditEvents.LoginUnavailable, exception: error);

        Assert.Same(error, sink.Exception);
    }

    private sealed class SinkLogger : ILogger<AuthAudit>
    {
        public LogLevel Level { get; private set; }
        public string Message { get; private set; } = "";
        public Exception? Exception { get; private set; }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Level = logLevel;
            Message = formatter(state, exception);
            Exception = exception;
        }
    }
}

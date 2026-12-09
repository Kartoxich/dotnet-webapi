using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Logout;
using Microsoft.Extensions.Logging;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Logout;

public class LogoutHandlerTests
{
    [Fact]
    public void Logout_LogsOnlyTheLogoutEvent()
    {
        var logger = new CapturingLogger();

        new LogoutHandler(logger).Logout();

        var entry = Assert.Single(logger.Lines);
        Assert.Equal(AuthAuditEvents.Logout, entry);
    }

    private sealed class CapturingLogger : ILogger<LogoutHandler>
    {
        public List<string> Lines { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Lines.Add(formatter(state, exception));
    }
}

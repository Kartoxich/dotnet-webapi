using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth;

/// <summary>
/// Real <see cref="AuthAudit"/> writing into memory. Tests assert on the structured <see cref="Entries"/>
/// and on the rendered <see cref="Text"/> (the "never log secrets" checks run against what is really written).
/// </summary>
internal sealed class CapturingAudit : IAuthAudit
{
    public sealed record Entry(LogLevel Level, string Event, AuditFields Fields, Exception? Exception);

    private readonly List<Entry> _entries = [];
    private readonly List<string> _lines = [];
    private readonly AuthAudit _inner;

    public CapturingAudit()
    {
        var options = Options.Create(new AuditOptions { UnknownUserKey = new string('k', 32) });
        _inner = new AuthAudit(new Sink(_lines), new HttpContextAccessor(), options);
    }

    public IReadOnlyList<Entry> Entries
    {
        get { lock (_entries) { return [.. _entries]; } }
    }

    public IReadOnlyList<string> Lines
    {
        get { lock (_lines) { return [.. _lines]; } }
    }

    public string Text => string.Join("\n", Lines);

    public void Write(LogLevel level, string auditEvent, AuditFields? fields = null, Exception? exception = null)
    {
        lock (_entries)
        {
            _entries.Add(new Entry(level, auditEvent, fields ?? AuditFields.None, exception));
        }

        _inner.Write(level, auditEvent, fields, exception);
    }

    public AuditUserId UnknownUserId(string normalizedEmail) => _inner.UnknownUserId(normalizedEmail);

    private sealed class Sink(List<string> lines) : ILogger<AuthAudit>
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            lock (lines)
            {
                lines.Add(formatter(state, exception) + exception);
            }
        }
    }
}

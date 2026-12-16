namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;

public interface IAuthAudit
{
    void Write(LogLevel level, string auditEvent, AuditFields? fields = null, Exception? exception = null);

    /// <summary>Stable pseudonym for an email that has no user, so the email itself is never logged.</summary>
    AuditUserId UnknownUserId(string normalizedEmail);
}

using System.Security.Cryptography;
using System.Text;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using Microsoft.Extensions.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;

public sealed class AuthAudit(
    ILogger<AuthAudit> logger,
    IHttpContextAccessor http,
    IOptions<AuditOptions> options) : IAuthAudit
{
    private const int UnknownUserIdBytes = 16;

    private readonly byte[] _key = options.Value.KeyBytes;

    public void Write(LogLevel level, string auditEvent, AuditFields? fields = null, Exception? exception = null)
    {
        AuditFields f = fields ?? AuditFields.None;

        logger.Log(
            level,
            exception,
            "{Event} user={UserId} method={Method} attempt={AttemptId} result={Result} reason={Reason} request={RequestId}",
            auditEvent, f.UserId, f.Method, f.AttemptId, f.Result ?? ResultOf(auditEvent), f.Reason, http.HttpContext?.TraceIdentifier);
    }

    private static string ResultOf(string auditEvent) =>
        auditEvent.EndsWith(".succeeded", StringComparison.Ordinal)
        || auditEvent is AuthAuditEvents.ConfirmationSent
            or AuthAuditEvents.LoginChallengeCreated
            or AuthAuditEvents.Logout
            ? "success"
            : "failure";

    public AuditUserId UnknownUserId(string normalizedEmail)
    {
        byte[] mac = HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes(normalizedEmail));
        return new AuditUserId(Convert.ToHexStringLower(mac.AsSpan(0, UnknownUserIdBytes)));
    }
}

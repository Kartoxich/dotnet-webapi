using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Logout;

public sealed class LogoutHandler(IJwtService jwt, IAuthAudit audit)
{
    public void Logout(string? accessToken)
    {
        Guid? userId = jwt.ValidateAccess(accessToken).UserId;
        audit.Write(LogLevel.Information, AuthAuditEvents.Logout,
            new AuditFields(UserId: userId is { } id ? id : (AuditUserId?)null));
    }
}

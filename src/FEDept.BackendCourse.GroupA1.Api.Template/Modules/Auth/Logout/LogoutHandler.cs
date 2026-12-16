namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Logout;

public sealed class LogoutHandler(IAuthAudit audit)
{
    public void Logout() => audit.Write(LogLevel.Information, AuthAuditEvents.Logout);
}

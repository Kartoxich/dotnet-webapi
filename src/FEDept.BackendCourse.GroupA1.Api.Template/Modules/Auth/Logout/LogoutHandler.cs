namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Logout;

public sealed class LogoutHandler(ILogger<LogoutHandler> logger)
{
    public void Logout() => logger.LogInformation("{Event}", AuthAuditEvents.Logout);
}

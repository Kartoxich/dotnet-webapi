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
        var audit = new CapturingAudit();

        new LogoutHandler(audit).Logout();

        var entry = Assert.Single(audit.Entries);
        Assert.Equal(AuthAuditEvents.Logout, entry.Event);
        Assert.Equal(AuditFields.None, entry.Fields);
    }
}

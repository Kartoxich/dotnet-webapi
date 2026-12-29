using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Jwt;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Logout;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Logout;

public class LogoutHandlerTests
{
    [Fact]
    public void Logout_WithoutCookie_LogsTheEventWithoutUser()
    {
        var audit = new CapturingAudit();

        var jwt = new JwtService(Options.Create(new JwtOptions
        {
            AccessSecret = new string('a', 32),
            RefreshSecret = new string('r', 32),
            Issuer = "issuer",
            Audience = "audience",
        }), TimeProvider.System);

        new LogoutHandler(jwt, audit).Logout(null);

        var entry = Assert.Single(audit.Entries);
        Assert.Equal(AuthAuditEvents.Logout, entry.Event);
        Assert.Equal(AuditFields.None, entry.Fields);
    }
}

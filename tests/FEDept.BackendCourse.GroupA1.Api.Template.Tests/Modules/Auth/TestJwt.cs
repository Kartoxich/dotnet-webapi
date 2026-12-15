using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Jwt;
using Microsoft.Extensions.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth;

internal static class TestJwt
{
    public static JwtService Create(TimeProvider time) => new(
        Options.Create(new JwtOptions
        {
            AccessSecret = "access-secret-access-secret-access-1234",
            RefreshSecret = "refresh-secret-refresh-secret-refresh-1234",
            Issuer = "test-issuer",
            Audience = "test-audience",
        }),
        time);
}

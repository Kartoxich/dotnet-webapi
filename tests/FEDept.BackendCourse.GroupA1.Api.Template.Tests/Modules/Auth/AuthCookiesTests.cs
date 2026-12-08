using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Jwt;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth;

public class AuthCookiesTests
{
    private static string[] SetCookies()
    {
        var context = new DefaultHttpContext();
        AuthCookies.Append(context.Response, new TokenPair("access-value", "refresh-value"));
        return context.Response.Headers.SetCookie.ToArray()!;
    }

    [Fact]
    public void Append_SetsBothCookies()
    {
        var cookies = SetCookies();

        Assert.Equal(2, cookies.Length);
        Assert.Contains(cookies, c => c.StartsWith("access_token=access-value"));
        Assert.Contains(cookies, c => c.StartsWith("refresh_token=refresh-value"));
    }

    [Fact]
    public void Append_BothCookiesAreHttpOnlySecureStrictWithoutDomain()
    {
        foreach (var cookie in SetCookies())
        {
            Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("domain=", cookie, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void Append_UsesPathsAndTokenLifetimes()
    {
        var cookies = SetCookies();
        var access = cookies.Single(c => c.StartsWith("access_token="));
        var refresh = cookies.Single(c => c.StartsWith("refresh_token="));

        Assert.Contains("path=/;", access + ";", StringComparison.OrdinalIgnoreCase);
        Assert.Contains($"max-age={(int)JwtService.AccessLifetime.TotalSeconds}", access, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/auth/refresh", refresh, StringComparison.OrdinalIgnoreCase);
        Assert.Contains($"max-age={(int)JwtService.RefreshLifetime.TotalSeconds}", refresh, StringComparison.OrdinalIgnoreCase);
    }
}

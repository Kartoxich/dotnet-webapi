using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Jwt;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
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

    private static string[] Cleared()
    {
        var context = new DefaultHttpContext();
        AuthCookies.Clear(context.Response);
        return context.Response.Headers.SetCookie.ToArray()!;
    }

    [Fact]
    public void Clear_ExpiresBothCookiesInThePast()
    {
        var cookies = Cleared();

        Assert.Equal(2, cookies.Length);
        foreach (var cookie in cookies)
        {
            Assert.Contains("expires=Thu, 01 Jan 1970", cookie, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Contains(cookies, c => c.StartsWith("access_token=;"));
        Assert.Contains(cookies, c => c.StartsWith("refresh_token=;"));
    }

    [Fact]
    public void Clear_UsesTheSamePathsAsAppend()
    {
        var cookies = Cleared();

        Assert.Contains("path=/;", cookies.Single(c => c.StartsWith("access_token=")) + ";", StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/auth/refresh", cookies.Single(c => c.StartsWith("refresh_token=")), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Clear_HasTheSameSecurityAttributesAsAppendAndNoDomain()
    {
        foreach (var cookie in Cleared())
        {
            Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("domain=", cookie, StringComparison.OrdinalIgnoreCase);
        }
    }

    private static DefaultHttpContext CrossSiteContext() => new()
    {
        RequestServices = new ServiceCollection()
            .AddSingleton(Microsoft.Extensions.Options.Options.Create(
                new CorsOptions { TrustedOrigin = "https://app.example.com", CrossSite = true }))
            .BuildServiceProvider(),
    };

    [Fact]
    public void CrossSite_AppendUsesSameSiteNoneAndStaysSecure()
    {
        var context = CrossSiteContext();
        AuthCookies.Append(context.Response, new TokenPair("a", "r"));

        foreach (var cookie in context.Response.Headers.SetCookie.ToArray()!)
        {
            Assert.Contains("samesite=none", cookie, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void CrossSite_ClearHasExactlyTheAttributesOfAppend()
    {
        var appended = CrossSiteContext();
        AuthCookies.Append(appended.Response, new TokenPair("a", "r"));
        var cleared = CrossSiteContext();
        AuthCookies.Clear(cleared.Response);

        static string Attributes(string cookie) =>
            string.Join(";", cookie.Split(';').Skip(1).Select(x => x.Trim().ToLowerInvariant())
                .Where(x => x.StartsWith("path=") || x is "secure" or "httponly" || x.StartsWith("samesite=")).Order());

        foreach (var name in new[] { "access_token=", "refresh_token=" })
        {
            Assert.Equal(
                Attributes(appended.Response.Headers.SetCookie.Single(c => c!.StartsWith(name))!),
                Attributes(cleared.Response.Headers.SetCookie.Single(c => c!.StartsWith(name))!));
        }
    }
}

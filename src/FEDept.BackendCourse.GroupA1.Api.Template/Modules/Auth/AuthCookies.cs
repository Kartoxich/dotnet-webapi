using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Jwt;
using Microsoft.Extensions.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;

public static class AuthCookies
{
    public const string AccessName = "access_token";
    public const string RefreshName = "refresh_token";

    private const string AccessPath = "/";
    private const string RefreshPath = "/auth/refresh";

    public static void Append(HttpResponse response, TokenPair tokens)
    {
        SameSiteMode sameSite = SameSiteFor(response);
        response.Cookies.Append(AccessName, tokens.Access, Options(AccessPath, sameSite, JwtService.AccessLifetime));
        response.Cookies.Append(RefreshName, tokens.Refresh, Options(RefreshPath, sameSite, JwtService.RefreshLifetime));
    }

    public static void Clear(HttpResponse response)
    {
        SameSiteMode sameSite = SameSiteFor(response);
        response.Cookies.Delete(AccessName, Options(AccessPath, sameSite));
        response.Cookies.Delete(RefreshName, Options(RefreshPath, sameSite));
    }

    private static SameSiteMode SameSiteFor(HttpResponse response)
    {
        bool crossSite = response.HttpContext.RequestServices
            ?.GetService<IOptions<CorsOptions>>()?.Value.CrossSite ?? false;
        return crossSite ? SameSiteMode.None : SameSiteMode.Strict;
    }

    private static CookieOptions Options(string path, SameSiteMode sameSite, TimeSpan? maxAge = null) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = sameSite,
        IsEssential = true,
        Path = path,
        MaxAge = maxAge,
    };
}

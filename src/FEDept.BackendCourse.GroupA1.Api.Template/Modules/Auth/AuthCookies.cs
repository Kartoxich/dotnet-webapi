using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Jwt;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;

public static class AuthCookies
{
    public const string AccessName = "access_token";
    public const string RefreshName = "refresh_token";

    private const string AccessPath = "/";
    private const string RefreshPath = "/auth/refresh";

    public static void Append(HttpResponse response, TokenPair tokens)
    {
        response.Cookies.Append(AccessName, tokens.Access, Options(AccessPath, JwtService.AccessLifetime));
        response.Cookies.Append(RefreshName, tokens.Refresh, Options(RefreshPath, JwtService.RefreshLifetime));
    }

    public static void Clear(HttpResponse response)
    {
        response.Cookies.Delete(AccessName, Options(AccessPath));
        response.Cookies.Delete(RefreshName, Options(RefreshPath));
    }

    private static CookieOptions Options(string path, TimeSpan? maxAge = null) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        IsEssential = true,
        Path = path,
        MaxAge = maxAge,
    };
}

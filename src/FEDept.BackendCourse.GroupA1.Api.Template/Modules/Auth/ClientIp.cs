namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;

/// <summary>The single definition of the caller's IP for every auth limit, so they always agree.</summary>
public static class ClientIp
{
    private const string Unknown = "unknown";

    public static string From(HttpContext http) => http.Connection.RemoteIpAddress?.ToString() ?? Unknown;
}

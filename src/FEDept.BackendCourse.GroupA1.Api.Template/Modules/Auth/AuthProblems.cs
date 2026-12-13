using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;

public static class AuthProblems
{
    public static IResult InvalidSession() => AuthProblem.Response(
        AuthErrorTypes.InvalidSession,
        "Invalid session",
        StatusCodes.Status401Unauthorized);

    public static IResult InvalidCredentials() => AuthProblem.Response(
        AuthErrorTypes.InvalidCredentials,
        "Invalid email or password",
        StatusCodes.Status401Unauthorized);

    public static IResult ServiceUnavailable() => AuthProblem.Response(
        AuthErrorTypes.ServiceUnavailable,
        "Service temporarily unavailable",
        StatusCodes.Status503ServiceUnavailable);
}

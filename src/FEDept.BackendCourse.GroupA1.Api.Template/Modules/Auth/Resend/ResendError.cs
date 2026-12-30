using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Resend;

public static class ResendError
{
    public static IResult Throttled(TimeSpan retryAfter) => AuthProblem.Response(
        AuthErrorTypes.ResendRateLimit,
        "Resend requested too often",
        StatusCodes.Status429TooManyRequests,
        AuthProblem.RetryAfter(retryAfter));
}

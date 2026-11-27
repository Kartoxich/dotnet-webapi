using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Resend;

public static class ResendError
{
    public static IResult Throttled() => Results.Problem(
        title: "Resend requested too often",
        type: AuthErrorTypes.ResendRateLimit,
        statusCode: StatusCodes.Status429TooManyRequests);
}

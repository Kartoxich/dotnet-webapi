using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

public static class ConfirmError
{
    public static IResult InvalidCode() => AuthProblem.Response(
        AuthErrorTypes.CodeInvalid, "Code is not valid", StatusCodes.Status400BadRequest);

    public static IResult AttemptsExhausted() => AuthProblem.Response(
        AuthErrorTypes.AttemptsExhausted, "Too many attempts", StatusCodes.Status429TooManyRequests);
}

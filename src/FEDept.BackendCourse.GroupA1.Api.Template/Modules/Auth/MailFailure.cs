using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;

public static class MailFailure
{
    public static IResult Response() => AuthProblem.Response(
        AuthErrorTypes.MailNotSent,
        "Confirmation email could not be sent",
        StatusCodes.Status503ServiceUnavailable,
        detail: "The account is waiting for confirmation. Use the resend endpoint to try the email again.");
}

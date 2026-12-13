using System.Diagnostics;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Resend;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login.Resend;

public static class LoginResendResponses
{
    public static IResult From(LoginResendResult result) => result switch
    {
        LoginResendResult.Accepted accepted
            => Results.Accepted(value: ConfirmationTicketResponses.From(accepted.Ticket)),

        LoginResendResult.InvalidRequest invalid
            => TypedResults.ValidationProblem(invalid.Errors.ToDictionary()),

        LoginResendResult.InvalidAttempt => ConfirmError.InvalidCode(),

        LoginResendResult.AttemptsExhausted => ConfirmError.AttemptsExhausted(),

        LoginResendResult.Throttled throttled => ResendError.Throttled(throttled.RetryAfter),

        LoginResendResult.MailFailed failed => ConfirmationTicketResponses.MailFailed(failed.Ticket),

        LoginResendResult.Unavailable => AuthProblems.ServiceUnavailable(),

        _ => throw new UnreachableException(),
    };
}

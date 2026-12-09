using System.Diagnostics;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Resend;

public static class ResendResponses
{
    public static IResult From(ResendResult result) => result switch
    {
        ResendResult.Accepted { Ticket: { } ticket }
            => Results.Accepted(value: ConfirmationTicketResponses.From(ticket)),

        ResendResult.Accepted
            => Results.Accepted(value: ConfirmationTicketResponses.Neutral()),

        ResendResult.Throttled throttled => ResendError.Throttled(throttled.RetryAfter),

        ResendResult.MailFailed => MailFailure.Response(),

        ResendResult.InvalidRequest invalid
            => TypedResults.ValidationProblem(invalid.Errors.ToDictionary()),

        _ => throw new UnreachableException(),
    };
}

using System.Diagnostics;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;

public sealed record RegisterResponse(
    Guid Id,
    string Email,
    string Status);

public static class RegisterResponses
{
    public static IResult From(RegisterResult result) => result switch
    {
        RegisterResult.Created created => Created(created.Id, created.Email),

        RegisterResult.Pending { Ticket: var ticket }
            => Results.Accepted(value: ConfirmationTicketResponses.From(ticket)),

        RegisterResult.EmailTaken => AuthProblem.Response(
            AuthErrorTypes.EmailTaken, "Email is already registered", StatusCodes.Status409Conflict),

        RegisterResult.MailFailed => MailFailure.Response(),

        RegisterResult.InvalidRequest invalid
            => TypedResults.ValidationProblem(invalid.Errors.ToDictionary()),

        _ => throw new UnreachableException(),
    };

    private static IResult Created(Guid id, string email) => Results.Created(
        uri: $"/auth/users/{id}",
        value: new RegisterResponse(id, email, UserStatus.Active.ToColumn()));
}

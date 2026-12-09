using System.Diagnostics;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

public sealed record ConfirmResponse(
    Guid Id,
    string Email,
    string Status);

public static class ConfirmResponses
{
    public static IResult From(ConfirmResult result) => result switch
    {
        ConfirmResult.Succeeded succeeded
            => TypedResults.Ok(new ConfirmResponse(
                succeeded.Id, succeeded.Email, UserStatus.Active.ToColumn())),

        ConfirmResult.AttemptsExhausted => ConfirmError.AttemptsExhausted(),

        ConfirmResult.InvalidCode => ConfirmError.InvalidCode(),

        ConfirmResult.InvalidRequest invalid
            => TypedResults.ValidationProblem(invalid.Errors.ToDictionary()),
        _ => throw new UnreachableException(),
    };
}

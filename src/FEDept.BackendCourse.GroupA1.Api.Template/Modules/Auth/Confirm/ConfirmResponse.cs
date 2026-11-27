namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

public sealed record ConfirmResponse(
    Guid Id,
    string Email,
    string Status);

public static class ConfirmResponses
{
    public static IResult From(ConfirmResult r) => r.Outcome switch
    {
        ConfirmOutcome.Success when r.Id is { } id && r.Email is { } email
            => TypedResults.Ok(new ConfirmResponse(id, email, UserStatus.Active.ToColumn())),

        ConfirmOutcome.AttemptsExhausted => ConfirmError.AttemptsExhausted(),
        ConfirmOutcome.InvalidCode => ConfirmError.InvalidCode(),

        ConfirmOutcome.InvalidRequest when r.Errors is { } errors
            => TypedResults.ValidationProblem(errors),

        _ => throw new ArgumentOutOfRangeException(nameof(r), r.Outcome, "Unmapped confirm outcome"),
    };
}

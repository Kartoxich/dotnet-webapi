namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

public readonly record struct JwtCheckResult(Guid? UserId, TokenFailure? Failure)
{
    public bool IsValid => Failure is null && UserId is not null;

    public static JwtCheckResult Success(Guid userId) => new(userId, null);

    public static JwtCheckResult Fail(TokenFailure failure) => new(null, failure);
}

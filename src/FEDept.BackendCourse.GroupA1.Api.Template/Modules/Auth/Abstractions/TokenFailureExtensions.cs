namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

public static class TokenFailureExtensions
{
    public static string ToAuditReason(this TokenFailure failure) => failure switch
    {
        TokenFailure.Missing => "missing",
        TokenFailure.Malformed => "malformed",
        TokenFailure.Signature => "signature",
        TokenFailure.Expired => "expired",
        TokenFailure.Claims => "claims",
        TokenFailure.TokenUse => "token_use",
        TokenFailure.UserInactive => "user_inactive",
        _ => throw new ArgumentOutOfRangeException(nameof(failure), failure, "Unknown token failure"),
    };
}

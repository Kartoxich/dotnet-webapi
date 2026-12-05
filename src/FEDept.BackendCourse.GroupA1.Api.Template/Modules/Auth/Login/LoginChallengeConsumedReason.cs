namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;

public enum LoginChallengeConsumedReason
{
    Confirmed,
    Replaced,
    AttemptsExhausted,
    UserInactive
}

public static class LoginChallengeConsumedReasonExtensions
{
    public static string ToColumn(this LoginChallengeConsumedReason reason) => reason switch
    {
        LoginChallengeConsumedReason.Confirmed => "confirmed",
        LoginChallengeConsumedReason.Replaced => "replaced",
        LoginChallengeConsumedReason.AttemptsExhausted => "attempts_exhausted",
        LoginChallengeConsumedReason.UserInactive => "user_inactive",
        _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, null)
    };

    public static LoginChallengeConsumedReason FromColumn(string s) => s switch
    {
        "confirmed" => LoginChallengeConsumedReason.Confirmed,
        "replaced" => LoginChallengeConsumedReason.Replaced,
        "attempts_exhausted" => LoginChallengeConsumedReason.AttemptsExhausted,
        "user_inactive" => LoginChallengeConsumedReason.UserInactive,
        _ => throw new InvalidOperationException($"Unknown login challenge consumed reason: {s}"),
    };
}

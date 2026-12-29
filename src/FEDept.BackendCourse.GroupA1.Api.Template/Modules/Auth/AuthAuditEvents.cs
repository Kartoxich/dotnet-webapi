namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;

public static class AuthAuditEvents
{
    public const string RegisterSucceeded = "auth.register.succeeded";
    public const string RegisterRejected = "auth.register.rejected";
    public const string RegisterMailFailed = "auth.register.mail_failed";
    public const string RequestRejected = "auth.request.rejected";
    public const string RequestUnavailable = "auth.request.unavailable";
    public const string RegisterEmailTaken = "auth.register.email_taken";

    public const string ConfirmationSent = "auth.confirmation.sent";
    public const string ConfirmationThrottled = "auth.confirmation.throttled";
    public const string ConfirmationMailFailed = "auth.confirmation.mail_failed";

    public const string ConfirmSucceeded = "auth.confirm.succeeded";
    public const string ConfirmRejected = "auth.confirm.rejected";
    public const string ConfirmCodeMismatch = "auth.confirm.code_mismatch";
    public const string ConfirmAttemptsExhausted = "auth.confirm.attempts_exhausted";

    public const string ResendSucceeded = "auth.resend.succeeded";
    public const string ResendThrottled = "auth.resend.throttled";
    public const string ResendMailFailed = "auth.resend.mail_failed";
    public const string ResendRejected = "auth.resend.rejected";

    public const string LoginSucceeded = "auth.login.succeeded";
    public const string LoginRejected = "auth.login.rejected";
    public const string LoginFailed = "auth.login.failed";
    public const string LoginUnavailable = "auth.login.unavailable";
    public const string LoginChallengeCreated = "auth.login.challenge_created";
    public const string LoginFailureLimited = "auth.login.failure_limited";
    public const string LoginThrottled = "auth.login.throttled";

    public const string LoginConfirmSucceeded = "auth.login.confirm.succeeded";
    public const string LoginConfirmRejected = "auth.login.confirm.rejected";
    public const string LoginConfirmCodeMismatch = "auth.login.confirm.code_mismatch";
    public const string LoginConfirmAttemptsExhausted = "auth.login.confirm.attempts_exhausted";
    public const string LoginConfirmUserInactive = "auth.login.confirm.user_inactive";
    public const string LoginConfirmExpired = "auth.login.confirm.expired";
    public const string LoginConfirmUnavailable = "auth.login.confirm.unavailable";

    public const string LoginResendSucceeded = "auth.login.resend.succeeded";
    public const string LoginResendThrottled = "auth.login.resend.throttled";
    public const string LoginResendRejected = "auth.login.resend.rejected";
    public const string LoginResendUnavailable = "auth.login.resend.unavailable";

    public const string RefreshSucceeded = "auth.refresh.succeeded";
    public const string RefreshRejected = "auth.refresh.rejected";
    public const string RefreshUnavailable = "auth.refresh.unavailable";

    public const string Logout = "auth.logout";

    public const string AccessRejected = "auth.access.rejected";
    public const string AccessUnavailable = "auth.access.unavailable";

    public const string CsrfRejected = "auth.csrf.rejected";
    public const string RateLimited = "auth.rate_limited";
}

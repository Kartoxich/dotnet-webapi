namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;

public static class AuthAuditEvents
{
    public const string RegisterSucceeded = "auth.register.succeeded";
    public const string RegisterRejected = "auth.register.rejected";
    public const string RegisterEmailTaken = "auth.register.email_taken";
    public const string RegisterMailFailed = "auth.register.mail_failed";

    public const string ConfirmationSent = "auth.confirmation.sent";

    public const string ConfirmSucceeded = "auth.confirm.succeeded";
    public const string ConfirmRejected = "auth.confirm.rejected";
    public const string ConfirmCodeMismatch = "auth.confirm.code_mismatch";
    public const string ConfirmAttemptsExhausted = "auth.confirm.attempts_exhausted";

    public const string ResendSucceeded = "auth.resend.succeeded";
    public const string ResendThrottled = "auth.resend.throttled";
    public const string ResendMailFailed = "auth.resend.mail_failed";
    public const string ResendRejected = "auth.resend.rejected";
}

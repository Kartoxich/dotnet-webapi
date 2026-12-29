namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

public static class AuthErrorTypes
{
    private const string Prefix = "urn:fedept:auth:";

    public const string EmailTaken = Prefix + "email-taken";
    public const string RegisterRateLimit = Prefix + "register-rate-limit";
    public const string MailNotSent = Prefix + "mail-not-sent";

    public const string CodeInvalid = Prefix + "code-invalid";
    public const string AttemptsExhausted = Prefix + "attempts-exhausted";
    public const string ConfirmRateLimit = Prefix + "confirm-rate-limit";
    public const string ResendRateLimit = Prefix + "resend-rate-limit";

    public const string LoginRateLimit = Prefix + "login-rate-limit";
    public const string LoginFailureLimit = Prefix + "login-failure-limit";
    public const string RefreshRateLimit = Prefix + "refresh-rate-limit";

    public const string InvalidCredentials = Prefix + "invalid-credentials";
    public const string InvalidSession = Prefix + "invalid-session";
    public const string CsrfRejected = Prefix + "csrf-rejected";
    public const string HttpsRequired = Prefix + "https-required";
    public const string ServiceUnavailable = Prefix + "service-unavailable";
}

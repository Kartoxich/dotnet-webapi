using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.OptionsValidators;
using Microsoft.Extensions.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration;

public static class OptionsRegistration
{
    private const string CodeSection = "Code";
    private const string EmailSection = "Email";
    private const string RegistrationSection = "Registration";
    private const string ResendSection = "Resend";
    private const string SmtpSection = "Smtp";
    private const string SecuritySection = "Security";

    public static IServiceCollection AddAppOptions(
        this IServiceCollection services,
        IConfiguration config)
    {
        #region Registration
        services.AddOptions<CodeOptions>()
            .Bind(config.GetSection(CodeSection))
            .Validate(o => o.MaxAttempts > 0, $"{CodeSection}:MaxAttempts must be positive.")
            .Validate(o => o.PerMinute > 0, $"{CodeSection}:PerMinute must be positive.")
            .Validate(o => o.TtlMinutes > 0, $"{CodeSection}:TtlMinutes must be positive.")
            .Validate(o => !string.IsNullOrWhiteSpace(o.Key), $"{CodeSection}:Key is required.")
            .Validate(o => o.MaxAttempts < o.PerMinute,
                $"{CodeSection}:MaxAttempts must be below {CodeSection}:PerMinute, " +
                "or the attempt lockout is unreachable behind the rate limiter.")
            .ValidateOnStart();

        services.AddOptions<ResendOptions>()
            .Bind(config.GetSection(ResendSection))
            .Validate(o => o.CooldownSeconds >= 1, $"{ResendSection}:CooldownSeconds must be positive.")
            .Validate(o => o.PerMinute > 0, $"{ResendSection}:PerMinute must be positive.")
            .ValidateOnStart();

        services.AddOptions<SmtpOptions>()
            .Bind(config.GetSection(SmtpSection))
            .Validate(o => !string.IsNullOrWhiteSpace(o.Host), $"{SmtpSection}:Host is required.")
            .Validate(o => o.Port is > 0 and <= 65535, $"{SmtpSection}:Port must be a valid port.")
            .Validate(o => !string.IsNullOrWhiteSpace(o.From), $"{SmtpSection}:From is required.")
            .Validate(o => Enum.IsDefined(o.Security),
                $"{SmtpSection}:Security must be one of: {string.Join(", ", Enum.GetNames<MailKit.Security.SecureSocketOptions>())}.")
            .ValidateOnStart();

        services.AddOptions<RegistrationOptions>()
            .Bind(config.GetSection(RegistrationSection))
            .Validate(o => o.PerMinute > 0, $"{RegistrationSection}:PerMinute must be positive.")
            .Validate(o => o.Method is "otp" or "magic_link",
                $"{RegistrationSection}:Method must be one of: otp, magic_link.")
            .ValidateOnStart();

        services.AddOptions<EmailOptions>()
            .Bind(config.GetSection(EmailSection))
            .Validate(o => IsLinkBase(o.ConfirmationLinkBaseUrl),
                $"{EmailSection}:ConfirmationLinkBaseUrl must be an absolute http(s) URL without a fragment.")
            .Validate(o => IsLinkBase(o.LoginConfirmationLinkBaseUrl),
                $"{EmailSection}:LoginConfirmationLinkBaseUrl must be an absolute http(s) URL without a fragment " +
                "(the token is appended as #token=...).")
            .ValidateOnStart();

        services.AddOptions<SecurityOptions>()
            .Bind(config.GetSection(SecuritySection))
            .Validate(o => o.WorkFactor is >= 4 and <= 31,
                $"{SecuritySection}:WorkFactor must be between 4 and 31.")
            .ValidateOnStart();
        #endregion

        #region Authentication
        services.AddOptions<JwtOptions>()
            .Bind(config.GetSection(JwtOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<JwtOptions>, JwtOptionsValidator>();

        services.AddOptions<LoginOptions>()
            .Bind(config.GetSection(LoginOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<LoginOptions>, LoginOptionsValidator>();

        services.AddOptions<RefreshOptions>()
            .Bind(config.GetSection(RefreshOptions.SectionName))
            .Validate(o => o.PerMinute > 0, $"{RefreshOptions.SectionName}:PerMinute must be positive.")
            .ValidateOnStart();

        services.AddOptions<CorsOptions>()
            .Bind(config.GetSection(CorsOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<CorsOptions>, CorsOptionsValidator>();

        services.AddOptions<AuditOptions>()
            .Bind(config.GetSection(AuditOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<AuditOptions>, AuditOptionsValidator>();
        #endregion

        return services;
    }

    // On Unix "/path" parses as an absolute file:// URI, so the scheme must be checked too.
    private static bool IsLinkBase(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out Uri? uri)
        && uri.Scheme is "http" or "https"
        && uri.Fragment.Length == 0;
}

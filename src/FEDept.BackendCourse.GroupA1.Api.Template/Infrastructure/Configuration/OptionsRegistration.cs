using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.OptionsValidators;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;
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
            .ValidateDataAnnotations()
            .Validate(o => o.PerMinute > ChallengeRules.MaxAttempts,
                $"{CodeSection}:PerMinute must be above {ChallengeRules.MaxAttempts}, " +
                "or the attempt lockout is unreachable behind the rate limiter.")
            .ValidateOnStart();

        services.AddOptions<ResendOptions>()
            .Bind(config.GetSection(ResendSection))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<SmtpOptions>()
            .Bind(config.GetSection(SmtpSection))
            .ValidateDataAnnotations()
            .Validate(o => Enum.IsDefined(o.Security),
                $"{SmtpSection}:Security must be one of: {string.Join(", ", Enum.GetNames<MailKit.Security.SecureSocketOptions>())}.")
            .ValidateOnStart();

        services.AddOptions<RegistrationOptions>()
            .Bind(config.GetSection(RegistrationSection))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<EmailOptions>()
            .Bind(config.GetSection(EmailSection))
            .ValidateDataAnnotations()
            .Validate(o => IsLinkBase(o.ConfirmationLinkBaseUrl),
                $"{EmailSection}:ConfirmationLinkBaseUrl must be an absolute http(s) URL without a fragment.")
            .Validate(o => IsLinkBase(o.LoginConfirmationLinkBaseUrl),
                $"{EmailSection}:LoginConfirmationLinkBaseUrl must be an absolute http(s) URL without a fragment " +
                "(the token is appended as #token=...).")
            .ValidateOnStart();

        services.AddOptions<SecurityOptions>()
            .Bind(config.GetSection(SecuritySection))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        #endregion

        #region Authentication
        services.AddOptions<JwtOptions>()
            .Bind(config.GetSection(JwtOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<JwtOptions>, JwtOptionsValidator>();

        services.AddOptions<LoginOptions>()
            .Bind(config.GetSection(LoginOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<LoginOptions>, LoginOptionsValidator>();

        services.AddOptions<RefreshOptions>()
            .Bind(config.GetSection(RefreshOptions.SectionName))
            .ValidateDataAnnotations()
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

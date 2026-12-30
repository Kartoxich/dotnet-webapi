using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Email;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Email.Templates;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Persistence;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Repositories;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Security;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Challenges;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Jwt;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login.Resend;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Logout;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Refresh;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Resend;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Session;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;

public static class AuthModule
{
    public static IServiceCollection AddAuthModule(this IServiceCollection services) => services
        .AddAuthPersistence()
        .AddRegistration()
        .AddLogin()
        .AddSessions()
        .AddSessionAuthentication()
        .AddEmail()
        .AddAuthRateLimiting()
        .AddAuthCors();

    private static IServiceCollection AddAuthPersistence(this IServiceCollection services) => services
        .AddScoped<UserRepository>()
        .AddScoped<IUserRegistrationRepository>(sp => sp.GetRequiredService<UserRepository>())
        .AddScoped<IUserCredentialsRepository>(sp => sp.GetRequiredService<UserRepository>())
        .AddScoped<IUserStatusRepository>(sp => sp.GetRequiredService<UserRepository>())
        .AddScoped<IRegistrationChallenges, ChallengeRepository>()
        .AddScoped<ILoginChallenges, LoginChallengeRepository>()
        .AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<AppDbContext>());

    private static IServiceCollection AddRegistration(this IServiceCollection services) => services
        .AddScoped<IChallengeDelivery, ChallengeDelivery>()
        .AddScoped<AttemptConfirmation>()
        .AddKeyedScoped<IConfirmationStrategy, CodeConfirmation>("otp")
        .AddKeyedScoped<IConfirmationStrategy, TokenConfirmation>("magic_link")
        .AddScoped<RegisterHandler>()
        .AddScoped<ConfirmHandler>()
        .AddScoped<ResendHandler>();

    private static IServiceCollection AddLogin(this IServiceCollection services) => services
        .AddScoped<DirectLoginCompletion>()
        .AddScoped<ConfirmationLoginCompletion>()
        .AddScoped<ILoginCompletion>(sp =>
            sp.GetRequiredService<IOptions<LoginOptions>>().Value.EmailConfirmationEnabled!.Value
                ? sp.GetRequiredService<ConfirmationLoginCompletion>()
                : sp.GetRequiredService<DirectLoginCompletion>())
        .AddScoped<LoginHandler>()
        .AddScoped<LoginConfirmHandler>()
        .AddScoped<LoginResendHandler>()
        .AddMemoryCache()
        .AddSingleton<ILoginFailureLimiter, LoginFailureLimiter>()
        .AddSingleton<DummyPasswordHash>();

    private static IServiceCollection AddSessions(this IServiceCollection services) => services
        .AddScoped<SessionVerifier>()
        .AddScoped<RefreshHandler>()
        .AddSingleton<LogoutHandler>()
        .AddHttpContextAccessor()
        .AddSingleton<IAuthAudit, AuthAudit>()
        .AddSingleton(TimeProvider.System)
        .AddSingleton<IPasswordHasher, BCryptPasswordHasher>()
        .AddSingleton<IJwtService, JwtService>()
        .AddSingleton<ITokenPairIssuer, TokenPairIssuer>();

    private static IServiceCollection AddSessionAuthentication(this IServiceCollection services)
    {
        services
            .AddAuthentication("session")
            .AddScheme<AuthenticationSchemeOptions, SessionAuthenticationHandler>("session", null);

        services.AddAuthorization();

        return services;
    }

    private static IServiceCollection AddEmail(this IServiceCollection services) => services
        .AddScoped<ConfirmationMailer>()
        .AddSingleton<IConfirmationEmailTemplate, OtpEmailTemplate>()
        .AddSingleton<IConfirmationEmailTemplate, MagicLinkEmailTemplate>()
        .AddSingleton<IConfirmationEmailTemplate, LoginOtpEmailTemplate>()
        .AddSingleton<IConfirmationEmailTemplate, LoginMagicLinkEmailTemplate>()
        .AddSingleton<IEmailSender, SmtpEmailSender>();
}

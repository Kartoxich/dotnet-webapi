using System.Text.Json;
using System.Text.Json.Serialization;
using FEDept.BackendCourse.GroupA1.Api.Template.Extensions;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Email;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Email.Templates;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Errors;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Persistence;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Repositories;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Security;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Challenges;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Csrf;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Jwt;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login.Resend;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Logout;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Refresh;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Resend;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Session;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Health;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddSpecificationSettingNames();
var connectionString = builder.Configuration.GetConnectionString("Default");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException("Missing ConnectionStrings:Default");
}

builder.Services.AddOpenApi(options => options.AddSchemaTransformer(ConfirmBodySchema.Apply))
    .AddAppOptions(builder.Configuration)
    .AddAppTelemetry()
    .AddProblemDetails()
    .AddExceptionHandler<ConflictExceptionHandler>()
    .AddExceptionHandler<BadRequestExceptionHandler>()
    .AddExceptionHandler<DatabaseUnavailableExceptionHandler>()
    .Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = true)
    .AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString))
    .AddScoped<UserRepository>()
    .AddScoped<IUserRegistrationRepository>(sp => sp.GetRequiredService<UserRepository>())
    .AddScoped<IUserActivationRepository>(sp => sp.GetRequiredService<UserRepository>())
    .AddScoped<IUserLookupRepository>(sp => sp.GetRequiredService<UserRepository>())
    .AddScoped<IUserCredentialsRepository>(sp => sp.GetRequiredService<UserRepository>())
    .AddScoped<IUserStatusRepository>(sp => sp.GetRequiredService<UserRepository>())
    .AddScoped<SessionVerifier>()
    .AddScoped<ChallengeRepository>()
    .AddScoped<IChallengeIssuer>(sp => sp.GetRequiredService<ChallengeRepository>())
    .AddScoped<IChallengeAttempts>(sp => sp.GetRequiredService<ChallengeRepository>())
    .AddScoped<ILoginChallenges, LoginChallengeRepository>()
    .AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<AppDbContext>())
    .AddScoped<IConfirmationMailer, ConfirmationMailer>()
    .AddScoped<IChallengeDelivery, ChallengeDelivery>()
    .AddScoped<IPendingRegistration, PendingRegistration>()
    .AddScoped<IAttemptConfirmation, AttemptConfirmation>()
    .AddKeyedScoped<IConfirmationStrategy, CodeConfirmation>("otp")
    .AddKeyedScoped<IConfirmationStrategy, TokenConfirmation>("magic_link")
    .AddScoped<RegisterHandler>()
    .AddScoped<ConfirmHandler>()
    .AddScoped<ResendHandler>()
    .AddScoped<DirectLoginCompletion>()
    .AddScoped<ConfirmationLoginCompletion>()
    .AddScoped<ILoginCompletion>(sp => sp.GetRequiredService<IOptions<LoginOptions>>().Value.EmailConfirmationEnabled!.Value
        ? sp.GetRequiredService<ConfirmationLoginCompletion>()
        : sp.GetRequiredService<DirectLoginCompletion>())
    .AddScoped<LoginHandler>()
    .AddScoped<LoginConfirmHandler>()
    .AddScoped<LoginResendHandler>()
    .AddScoped<RefreshHandler>()
    .AddHttpContextAccessor()
    .AddSingleton<IAuthAudit, AuthAudit>()
    .AddSingleton<LogoutHandler>()
    .AddMemoryCache()
    .AddSingleton<ILoginFailureLimiter, LoginFailureLimiter>()
    .AddSingleton(TimeProvider.System)
    .AddSingleton<IPasswordHasher, BCryptPasswordHasher>()
    .AddSingleton<IJwtService, JwtService>()
    .AddSingleton<ITokenPairIssuer, TokenPairIssuer>()
    .AddSingleton<DummyPasswordHash>()
    .AddSingleton<IConfirmationEmailTemplate, OtpEmailTemplate>()
    .AddSingleton<IConfirmationEmailTemplate, MagicLinkEmailTemplate>()
    .AddSingleton<IConfirmationEmailTemplate, LoginOtpEmailTemplate>()
    .AddSingleton<IConfirmationEmailTemplate, LoginMagicLinkEmailTemplate>()
    .AddSingleton<IEmailSender, SmtpEmailSender>()
    .AddAuthRateLimiting()
    .AddAuthCors()
    .ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(
        new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));
builder.Logging.AddAppTelemetry();

var app = builder.Build();

app.Services.GetRequiredService<DummyPasswordHash>();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseExceptionHandler();
app.UseMiddleware<UnsupportedMediaTypeAuditMiddleware>();
if (app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}
else
{
    app.UseHsts();
}

app.UseCors();
if (!app.Environment.IsDevelopment())
{
    app.UseMiddleware<HttpsOnlyMiddleware>();
}
app.UseMiddleware<CsrfMiddleware>();
app.UseRateLimiter();

app.MapHealthEndpoints(connectionString);
app.MapAuthEndpoints();

app.Run();

public partial class Program;

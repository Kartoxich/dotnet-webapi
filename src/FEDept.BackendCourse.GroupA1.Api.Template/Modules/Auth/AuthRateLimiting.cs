using System.Threading.RateLimiting;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;

public static class AuthRateLimiting
{
    public const string RegisterPolicyName = "register";
    public const string ConfirmPolicyName = "confirm";
    public const string ResendPolicyName = "resend";
    public const string LoginPolicyName = "login";
    public const string LoginConfirmPolicyName = "login-confirm";
    public const string LoginResendPolicyName = "login-resend";
    public const string RefreshPolicyName = "refresh";

    private static readonly IReadOnlyDictionary<string, (string Type, string Title)> Rejections =
        new Dictionary<string, (string, string)>
        {
            [RegisterPolicyName] = (AuthErrorTypes.RegisterRateLimit, "Too many registration attempts"),
            [ConfirmPolicyName] = (AuthErrorTypes.ConfirmRateLimit, "Too many confirmation attempts"),
            [ResendPolicyName] = (AuthErrorTypes.ResendRateLimit, "Too many resend attempts"),
            [LoginPolicyName] = (AuthErrorTypes.LoginRateLimit, "Too many login attempts"),
            [LoginConfirmPolicyName] = (AuthErrorTypes.ConfirmRateLimit, "Too many confirmation attempts"),
            [LoginResendPolicyName] = (AuthErrorTypes.ResendRateLimit, "Too many resend attempts"),
            [RefreshPolicyName] = (AuthErrorTypes.RefreshRateLimit, "Too many refresh attempts"),
        };

    public static IServiceCollection AddAuthRateLimiting(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.AddPolicy(RegisterPolicyName, http =>
                PerIp(http, http.RequestServices
                    .GetRequiredService<IOptions<RegistrationOptions>>().Value.PerMinute));

            options.AddPolicy(ConfirmPolicyName, http =>
                PerIp(http, http.RequestServices.GetRequiredService<IOptions<CodeOptions>>().Value.PerMinute));

            options.AddPolicy(ResendPolicyName, http =>
                PerIp(http, http.RequestServices.GetRequiredService<IOptions<ResendOptions>>().Value.PerMinute));

            options.AddPolicy(LoginPolicyName, http =>
                PerIp(http, http.RequestServices.GetRequiredService<IOptions<LoginOptions>>().Value.PerMinute));

            options.AddPolicy(LoginConfirmPolicyName, http =>
                PerIp(http, http.RequestServices.GetRequiredService<IOptions<CodeOptions>>().Value.PerMinute));

            options.AddPolicy(LoginResendPolicyName, http =>
                PerIp(http, http.RequestServices.GetRequiredService<IOptions<ResendOptions>>().Value.PerMinute));

            options.AddPolicy(RefreshPolicyName, http =>
                PerIp(http, http.RequestServices.GetRequiredService<IOptions<RefreshOptions>>().Value.PerMinute));

            options.OnRejected = async (context, ct) =>
            {
                string? policy = context.HttpContext.GetEndpoint()?.Metadata
                    .GetMetadata<EnableRateLimitingAttribute>()?.PolicyName;

                var (type, title) = policy is not null && Rejections.TryGetValue(policy, out var known)
                    ? known
                    : Rejections[RegisterPolicyName];

                context.HttpContext.RequestServices.GetRequiredService<IAuthAudit>().Write(
                    LogLevel.Warning, AuthAuditEvents.RateLimited, new AuditFields(Reason: policy ?? RegisterPolicyName));

                Dictionary<string, string>? headers = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out TimeSpan retry)
                    ? new() { ["Retry-After"] = ((int)Math.Ceiling(retry.TotalSeconds)).ToString() }
                    : null;

                await AuthProblem.Response(type, title, StatusCodes.Status429TooManyRequests, headers)
                    .ExecuteAsync(context.HttpContext);
            };
        });

        return services;
    }

    private static RateLimitPartition<string> PerIp(HttpContext http, int permitLimit) =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: ClientIp.From(http),
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permitLimit,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            });
}

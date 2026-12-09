using System.Threading.RateLimiting;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;

public static class AuthRateLimiting
{
    public const string RegisterPolicyName = "register";
    public const string ConfirmPolicyName = "confirm";
    public const string ResendPolicyName = "resend";
    public const string LoginPolicyName = "login";
    public const string RefreshPolicyName = "refresh";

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

            options.AddPolicy(RefreshPolicyName, http =>
                PerIp(http, http.RequestServices.GetRequiredService<IOptions<RefreshOptions>>().Value.PerMinute));

            options.OnRejected = async (context, ct) =>
            {
                var (type, title) = context.HttpContext.Request.Path.Value switch
                {
                    string p when p.StartsWith("/auth/register/confirm") =>
                        (AuthErrorTypes.ConfirmRateLimit, "Too many confirmation attempts"),
                    string p when p.StartsWith("/auth/register/resend") =>
                        (AuthErrorTypes.ResendRateLimit, "Too many resend attempts"),
                    string p when p.StartsWith("/auth/login") =>
                        (AuthErrorTypes.LoginRateLimit, "Too many login attempts"),
                    string p when p.StartsWith("/auth/refresh") =>
                        (AuthErrorTypes.RefreshRateLimit, "Too many refresh attempts"),
                    _ => (AuthErrorTypes.RegisterRateLimit, "Too many registration attempts")
                };

                var response = context.HttpContext.Response;
                response.StatusCode = StatusCodes.Status429TooManyRequests;

                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out TimeSpan retry))
                {
                    response.Headers.RetryAfter = ((int)Math.Ceiling(retry.TotalSeconds)).ToString();
                }

                await response.WriteAsJsonAsync(new ProblemDetails
                {
                    Type = type, Title = title, Status = StatusCodes.Status429TooManyRequests
                }, ct);
            };
        });

        return services;
    }

    private static RateLimitPartition<string> PerIp(HttpContext http, int permitLimit) =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permitLimit,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            });
}

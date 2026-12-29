using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Csrf;
using Microsoft.Extensions.Options;
using AspNetCorsOptions = Microsoft.AspNetCore.Cors.Infrastructure.CorsOptions;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;

public static class AuthCors
{
    public static IServiceCollection AddAuthCors(this IServiceCollection services)
    {
        services.AddCors();
        services.AddOptions<AspNetCorsOptions>()
            .Configure<IOptions<CorsOptions>>((cors, app) =>
            {
                string? origin = app.Value.TrustedOrigin;
                if (string.IsNullOrWhiteSpace(origin))
                {
                    return;
                }

                cors.AddDefaultPolicy(policy => policy
                    .WithOrigins(origin)
                    .AllowCredentials()
                    .WithHeaders("Content-Type", CsrfMiddleware.HeaderName)
                    .WithMethods("GET", "POST", "OPTIONS")
                    .WithExposedHeaders("Retry-After"));
            });

        return services;
    }
}

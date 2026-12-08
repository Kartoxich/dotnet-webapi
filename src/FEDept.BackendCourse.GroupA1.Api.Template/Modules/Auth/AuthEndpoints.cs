using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Resend;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;

public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this WebApplication app)
    {
        app.MapPost("/auth/register", async (RegisterRequest request, RegisterHandler handler, CancellationToken ct) =>
                RegisterResponses.From(await handler.RegisterAsync(request.Email, request.Password, ct)))
            .RequireRateLimiting(AuthRateLimiting.RegisterPolicyName)
            .WithRegistrationDocumentation();

        app.MapPost("/auth/register/confirm", async (ConfirmRequest request, ConfirmHandler handler, CancellationToken ct) =>
                ConfirmResponses.From(
                    await handler.ConfirmAsync(request.AttemptId, request.Code, request.Token, ct)))
            .RequireRateLimiting(AuthRateLimiting.ConfirmPolicyName)
            .WithConfirmationDocumentation();

        app.MapPost("/auth/register/resend", async (
                ResendRequest request, ResendHandler handler, CancellationToken ct) =>
                ResendResponses.From(await handler.ResendAsync(request.Email, ct)))
            .RequireRateLimiting(AuthRateLimiting.ResendPolicyName)
            .WithResendDocumentation();

        app.MapPost("/auth/login", async (
                LoginRequest request, LoginHandler handler, HttpContext http, CancellationToken ct) =>
                LoginResponses.From(await handler.LoginAsync(request.Email, request.Password, ct), http.Response))
            .RequireRateLimiting(AuthRateLimiting.LoginPolicyName)
            .WithLoginDocumentation();
    }
}

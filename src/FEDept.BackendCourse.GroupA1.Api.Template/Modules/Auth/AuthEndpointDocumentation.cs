using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Csrf;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;
using Microsoft.OpenApi;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;

public static class AuthEndpointDocumentation
{
    private const string AuthTag = "auth";

    private const string ValidationProblemSchema = "HttpValidationProblemDetails";

    public static RouteHandlerBuilder WithRegistrationDocumentation(
        this RouteHandlerBuilder builder) =>
        builder
            .WithTags(AuthTag)
            .WithCsrfResponse()
            .WithName("Register")
            .WithSummary("Register a guest account")
            .WithDescription(
                "Creates an account for the given email and password. With confirmation " +
                "required the account starts as pending and a code or a link is emailed; " +
                "otherwise it is active immediately.")
            .Produces<RegisterResponse>(StatusCodes.Status201Created)
            .Produces<ConfirmationTicketResponse>(StatusCodes.Status202Accepted)
            .Produces<ProblemDocument>(StatusCodes.Status400BadRequest)
            .Produces<ProblemDocument>(StatusCodes.Status409Conflict)
            .Produces<ProblemDocument>(StatusCodes.Status429TooManyRequests)
            .Produces<ProblemDocument>(StatusCodes.Status503ServiceUnavailable)
            .WithProblemSchema(StatusCodes.Status400BadRequest, ValidationProblemSchema);

    public static RouteHandlerBuilder WithConfirmationDocumentation(
        this RouteHandlerBuilder builder) =>
        builder
            .WithTags(AuthTag)
            .WithCsrfResponse()
            .WithName("ConfirmRegistration")
            .WithSummary("Confirm a pending registration")
            .WithDescription(
                "Confirms by a six-digit code sent with the attempt id, or by the token " +
                "of a magic link. The secret is only ever compared, never returned. " +
                "Opening a link with GET changes nothing: the client must POST the token.")
            .Produces<ConfirmResponse>(StatusCodes.Status200OK)
            .Produces<ProblemDocument>(StatusCodes.Status400BadRequest)
            .Produces<ProblemDocument>(StatusCodes.Status429TooManyRequests)
            .WithProblemSchema(StatusCodes.Status400BadRequest, ValidationProblemSchema);

    public static RouteHandlerBuilder WithResendDocumentation(
        this RouteHandlerBuilder builder) =>
        builder
            .WithTags(AuthTag)
            .WithCsrfResponse()
            .WithName("ResendConfirmation")
            .WithSummary("Send the confirmation email again")
            .WithDescription(
                "Issues a new code or link for a pending account. A new code replaces the " +
                "previous one and restarts its TTL. Asking again sooner than the cooldown " +
                "answers 429. An unknown or already active email gets the neutral answer, " +
                "which never reveals whether the account exists.")
            .Produces<ConfirmationTicketResponse>(StatusCodes.Status202Accepted)
            .Produces<ProblemDocument>(StatusCodes.Status400BadRequest)
            .Produces<ProblemDocument>(StatusCodes.Status429TooManyRequests)
            .Produces<ProblemDocument>(StatusCodes.Status503ServiceUnavailable)
            .WithProblemSchema(StatusCodes.Status400BadRequest, ValidationProblemSchema);

    public static RouteHandlerBuilder WithLoginDocumentation(
        this RouteHandlerBuilder builder) =>
        builder
            .WithTags(AuthTag)
            .WithCsrfResponse()
            .WithName("Login")
            .WithSummary("Log in with email and password")
            .WithDescription(
                "On success answers 204 with no body and sets two cookies: access_token " +
                "(Path=/, 15 minutes) and refresh_token (Path=/auth/refresh, 30 days), both " +
                "HttpOnly, Secure and SameSite=Strict. An unknown email, a wrong password and " +
                "an account that is not active all get the same 401, so the answer never " +
                "reveals whether the account exists. With sign-in confirmation enabled, a correct " +
                "password answers 202 with a ticket (method, attemptId, expiry) and emails a code " +
                "or a link; finish with POST /auth/login/confirm. A repeated login inside the " +
                "pause answers 429, and a failed mail answers 503 with the same ticket. After too many " +
                "failed attempts for one email from one IP, login answers 429 with Retry-After until the " +
                "window ends, even for the correct password.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ConfirmationTicketResponse>(StatusCodes.Status202Accepted)
            .Produces<ProblemDocument>(StatusCodes.Status400BadRequest)
            .Produces<ProblemDocument>(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDocument>(StatusCodes.Status429TooManyRequests)
            .Produces<ProblemDocument>(StatusCodes.Status503ServiceUnavailable)
            .WithProblemSchema(StatusCodes.Status400BadRequest, ValidationProblemSchema)
            .WithResponseDescription(
                StatusCodes.Status429TooManyRequests,
                "Two sources, both with Retry-After: the per-IP login rate limit " +
                "(urn:fedept:auth:login-rate-limit), or too many failed sign-ins for this email from this IP " +
                "(urn:fedept:auth:login-failure-limit). Tell them apart by the problem type.");

    public static RouteHandlerBuilder WithLoginConfirmDocumentation(
        this RouteHandlerBuilder builder) =>
        builder
            .WithTags(AuthTag)
            .WithCsrfResponse()
            .WithName("ConfirmLogin")
            .WithSummary("Finish a login with the emailed code or link")
            .WithDescription(
                "Send attemptId with the six-digit code, or only the token of a magic link, never both. " +
                "On success answers 204 and sets the same two cookies as a direct login. Unknown, " +
                "replaced, expired and wrong secrets all get the same 400. Five wrong codes burn the " +
                "attempt: the next call answers 429. The secret is only compared, never returned.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ProblemDocument>(StatusCodes.Status400BadRequest)
            .Produces<ProblemDocument>(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDocument>(StatusCodes.Status429TooManyRequests)
            .Produces<ProblemDocument>(StatusCodes.Status503ServiceUnavailable)
            .WithProblemSchema(StatusCodes.Status400BadRequest, ValidationProblemSchema);

    public static RouteHandlerBuilder WithLoginResendDocumentation(
        this RouteHandlerBuilder builder) =>
        builder
            .WithTags(AuthTag)
            .WithCsrfResponse()
            .WithName("ResendLoginConfirmation")
            .WithSummary("Send the sign-in code or link again")
            .WithDescription(
                "Takes the attemptId from the login ticket and emails a new secret of the same method; " +
                "the old one stops working and the attempt counter restarts. An expired attempt may be " +
                "resent. Asking sooner than the pause answers 429 with Retry-After. A failed mail answers " +
                "503 with the ticket, so the client can try again later.")
            .Produces<ConfirmationTicketResponse>(StatusCodes.Status202Accepted)
            .Produces<ProblemDocument>(StatusCodes.Status400BadRequest)
            .Produces<ProblemDocument>(StatusCodes.Status429TooManyRequests)
            .Produces<ProblemDocument>(StatusCodes.Status503ServiceUnavailable)
            .WithProblemSchema(StatusCodes.Status400BadRequest, ValidationProblemSchema);

    public static RouteHandlerBuilder WithRefreshDocumentation(
        this RouteHandlerBuilder builder) =>
        builder
            .WithTags(AuthTag)
            .WithCsrfResponse()
            .WithName("Refresh")
            .WithSummary("Get a new token pair from the refresh cookie")
            .WithDescription(
                "Reads only the refresh_token cookie, never a header or a body. On success " +
                "answers 204 and sets a fresh access_token and refresh_token. A missing, " +
                "invalid, expired or wrong-kind token, or a user that is gone or not active, " +
                "all get the same 401. The old refresh token is not revoked.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ProblemDocument>(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDocument>(StatusCodes.Status429TooManyRequests)
            .Produces<ProblemDocument>(StatusCodes.Status503ServiceUnavailable);

    public static RouteHandlerBuilder WithLogoutDocumentation(
        this RouteHandlerBuilder builder) =>
        builder
            .WithTags(AuthTag)
            .WithCsrfResponse()
            .WithName("Logout")
            .WithSummary("Log out by clearing both auth cookies")
            .WithDescription(
                "Always answers 204 and clears access_token and refresh_token, even when " +
                "they are missing or invalid. Tokens already issued stay valid until they expire.")
            .Produces(StatusCodes.Status204NoContent);

    private static RouteHandlerBuilder WithCsrfResponse(this RouteHandlerBuilder builder) =>
        builder
            .Produces<ProblemDocument>(StatusCodes.Status403Forbidden)
            .WithResponseDescription(
                StatusCodes.Status403Forbidden,
                "CSRF check failed (urn:fedept:auth:csrf-rejected): the Origin is not allowed, or in " +
                "cross-origin mode the X-CSRF-Protection header is not 1.")
            .AddOpenApiOperationTransformer((operation, _, _) =>
            {
                operation.Parameters ??= [];
                operation.Parameters.Add(new OpenApiParameter
                {
                    Name = CsrfMiddleware.HeaderName,
                    In = ParameterLocation.Header,
                    Required = false,
                    Description = "Must be 1 when the API is configured for a trusted cross-origin frontend " +
                                  "(Cors:TrustedOrigin); ignored in same-origin mode.",
                    Schema = new OpenApiSchema { Type = JsonSchemaType.String },
                });
                return Task.CompletedTask;
            });

    private static RouteHandlerBuilder WithResponseDescription(
        this RouteHandlerBuilder builder,
        int statusCode,
        string description) =>
        builder.AddOpenApiOperationTransformer((operation, _, _) =>
        {
            if (operation.Responses is not null &&
                operation.Responses.TryGetValue(statusCode.ToString(), out var response) &&
                response is OpenApiResponse concrete)
            {
                concrete.Description = description;
            }

            return Task.CompletedTask;
        });

    private static RouteHandlerBuilder WithProblemSchema(
        this RouteHandlerBuilder builder,
        int statusCode,
        string schema) =>
        builder.AddOpenApiOperationTransformer((operation, _, _) =>
        {
            var key = statusCode.ToString();
            if (operation.Responses is null || !operation.Responses.TryGetValue(key, out var response))
            {
                return Task.CompletedTask;
            }

            if (response.Content is not null &&
                response.Content.TryGetValue("application/json", out var media))
            {
                media.Schema = new OpenApiSchemaReference(schema, null, null);
            }

            return Task.CompletedTask;
        });
}

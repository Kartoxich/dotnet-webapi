using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Csrf;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;

public static class AuthEndpointDocumentation
{
    private const string AuthTag = "auth";

    private const string ProblemContentType = "application/problem+json";

    private const string Urn = "urn:fedept:auth:";

    public static RouteHandlerBuilder WithRegistrationDocumentation(
        this RouteHandlerBuilder builder) =>
        builder
            .WithTags(AuthTag)
            .WithName("Register")
            .WithSummary("Register a guest account")
            .WithDescription(
                "Creates an account for the given email and password. With confirmation " +
                "required the account starts as pending and a code or a link is emailed; " +
                "otherwise it is active immediately.")
            .Produces<RegisterResponse>(StatusCodes.Status201Created)
            .Produces<ConfirmationTicketResponse>(StatusCodes.Status202Accepted)
            .WithInvalidRequest(
                "The body is missing or is not valid JSON, or the email or password breaks the rules " +
                "(see the errors map).")
            .WithCsrfResponse()
            .WithProblem(StatusCodes.Status409Conflict,
                $"The email is already registered, active or pending ({Urn}email-taken).")
            .WithUnsupportedMediaType()
            .WithProblem(StatusCodes.Status429TooManyRequests,
                $"Per-IP registration rate limit ({Urn}register-rate-limit).")
            .WithRetryAfterHeader()
            .WithProblem(StatusCodes.Status503ServiceUnavailable,
                $"The confirmation email could not be sent ({Urn}mail-not-sent). The pending account is " +
                "kept: use POST /auth/register/resend. Or the database is unavailable " +
                $"({Urn}service-unavailable).");

    public static RouteHandlerBuilder WithConfirmationDocumentation(
        this RouteHandlerBuilder builder) =>
        builder
            .WithTags(AuthTag)
            .WithName("ConfirmRegistration")
            .WithSummary("Confirm a pending registration")
            .WithDescription(
                "Confirms by a six-digit code sent with the attempt id, or by the token " +
                "of a magic link. The secret is only ever compared, never returned. " +
                "Opening a link with GET changes nothing: the client must POST the token.")
            .Produces<ConfirmResponse>(StatusCodes.Status200OK)
            .WithInvalidRequest(
                "Either the request is not valid (errors map), or the code or token is wrong, expired, " +
                $"already used, or the attempt is unknown ({Urn}code-invalid). The fifth wrong code also " +
                "gets this answer.")
            .WithCsrfResponse()
            .WithUnsupportedMediaType()
            .WithProblem(StatusCodes.Status429TooManyRequests,
                $"The attempt was used up by five wrong codes ({Urn}attempts-exhausted), or the per-IP " +
                $"confirmation rate limit was hit ({Urn}confirm-rate-limit).")
            .WithRetryAfterHeader()
            .WithProblem(StatusCodes.Status503ServiceUnavailable,
                $"The database is unavailable ({Urn}service-unavailable).");

    public static RouteHandlerBuilder WithResendDocumentation(
        this RouteHandlerBuilder builder) =>
        builder
            .WithTags(AuthTag)
            .WithName("ResendConfirmation")
            .WithSummary("Send the confirmation email again")
            .WithDescription(
                "Issues a new code or link for a pending account. A new code replaces the " +
                "previous one and restarts its TTL. An unknown or already active email also " +
                "answers 202, with confirmationRequired false, an empty method and a zero attemptId.")
            .Produces<ConfirmationTicketResponse>(StatusCodes.Status202Accepted)
            .WithInvalidRequest("The body is missing or is not valid JSON, or the email is blank.")
            .WithCsrfResponse()
            .WithUnsupportedMediaType()
            .WithProblem(StatusCodes.Status429TooManyRequests,
                $"Asked again inside the cooldown, or the per-IP resend rate limit was hit ({Urn}resend-rate-limit).")
            .WithRetryAfterHeader()
            .WithProblem(StatusCodes.Status503ServiceUnavailable,
                $"The email could not be sent ({Urn}mail-not-sent), or the database is unavailable " +
                $"({Urn}service-unavailable).");

    public static RouteHandlerBuilder WithLoginDocumentation(
        this RouteHandlerBuilder builder) =>
        builder
            .WithTags(AuthTag)
            .WithName("Login")
            .WithSummary("Log in with email and password")
            .WithDescription(
                "On success answers 204 with no body and sets two cookies: access_token " +
                "(Path=/, 15 minutes) and refresh_token (Path=/auth/refresh, 30 days), both " +
                "HttpOnly, Secure and SameSite=Strict (None when Cors:CrossSite is on). With sign-in " +
                "confirmation enabled, a correct password answers 202 with a ticket (method, attemptId, " +
                "expiry) and emails a code or a link; finish with POST /auth/login/confirm.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ConfirmationTicketResponse>(StatusCodes.Status202Accepted)
            .WithInvalidRequest(
                "The body is missing or is not valid JSON, or the email or password is missing or " +
                "malformed.")
            .WithProblem(StatusCodes.Status401Unauthorized,
                "An unknown email, a wrong password and an account that is not active all get the same " +
                $"answer, so it never reveals whether the account exists ({Urn}invalid-credentials).")
            .WithCsrfResponse()
            .WithUnsupportedMediaType()
            .WithProblem(StatusCodes.Status429TooManyRequests,
                $"Three cases. Per-IP login rate limit ({Urn}login-rate-limit). A new sign-in code asked " +
                $"for inside the resend pause ({Urn}login-rate-limit). Too many failed sign-ins for this " +
                $"email from this IP, even with the correct password ({Urn}login-failure-limit). All send Retry-After.")
            .WithRetryAfterHeader()
            .WithProblem(StatusCodes.Status503ServiceUnavailable,
                $"The database or token signing is unavailable ({Urn}service-unavailable, problem body), " +
                "or the sign-in email could not be sent (body with attemptId and retryAfterSeconds).")
            .WithMailFailedBody(StatusCodes.Status503ServiceUnavailable);

    public static RouteHandlerBuilder WithLoginConfirmDocumentation(
        this RouteHandlerBuilder builder) =>
        builder
            .WithTags(AuthTag)
            .WithName("ConfirmLogin")
            .WithSummary("Finish a login with the emailed code or link")
            .WithDescription(
                "Send attemptId with the six-digit code, or only the token of a magic link, never both. " +
                "On success answers 204 and sets the same two cookies as a direct login. The secret is " +
                "only compared, never returned.")
            .Produces(StatusCodes.Status204NoContent)
            .WithInvalidRequest(
                "Either the request is not valid (errors map; this includes a token sent together with " +
                "attemptId or code), or the code or token is wrong, replaced, expired, already used, or " +
                $"the attempt is unknown ({Urn}code-invalid). The fifth wrong code also gets this answer.")
            .WithProblem(StatusCodes.Status401Unauthorized,
                $"The account stopped being active after the attempt was issued ({Urn}invalid-credentials).")
            .WithCsrfResponse()
            .WithUnsupportedMediaType()
            .WithProblem(StatusCodes.Status429TooManyRequests,
                $"The attempt was used up by five wrong codes ({Urn}attempts-exhausted), or the per-IP " +
                $"confirmation rate limit was hit ({Urn}confirm-rate-limit).")
            .WithRetryAfterHeader()
            .WithProblem(StatusCodes.Status503ServiceUnavailable,
                $"The database or token signing is unavailable ({Urn}service-unavailable).");

    public static RouteHandlerBuilder WithLoginResendDocumentation(
        this RouteHandlerBuilder builder) =>
        builder
            .WithTags(AuthTag)
            .WithName("ResendLoginConfirmation")
            .WithSummary("Send the sign-in code or link again")
            .WithDescription(
                "Takes the attemptId from the login ticket and emails a new secret of the same method; " +
                "the old one stops working and the attempt counter restarts. An expired attempt may be " +
                "resent.")
            .Produces<ConfirmationTicketResponse>(StatusCodes.Status202Accepted)
            .WithInvalidRequest(
                "Either attemptId is missing or malformed (errors map), or the attempt is unknown, " +
                $"already used, or its account is no longer active ({Urn}code-invalid).")
            .WithCsrfResponse()
            .WithUnsupportedMediaType()
            .WithProblem(StatusCodes.Status429TooManyRequests,
                $"Asked inside the resend pause or the per-IP resend rate limit was hit " +
                $"({Urn}resend-rate-limit), or the attempt was used up by wrong codes " +
                $"({Urn}attempts-exhausted, no Retry-After).")
            .WithRetryAfterHeader()
            .WithProblem(StatusCodes.Status503ServiceUnavailable,
                $"The database is unavailable ({Urn}service-unavailable, problem body), or the email " +
                "could not be sent (body with attemptId and retryAfterSeconds).")
            .WithMailFailedBody(StatusCodes.Status503ServiceUnavailable);

    public static RouteHandlerBuilder WithRefreshDocumentation(
        this RouteHandlerBuilder builder) =>
        builder
            .WithTags(AuthTag)
            .WithName("Refresh")
            .WithSummary("Get a new token pair from the refresh cookie")
            .WithDescription(
                "Reads only the refresh_token cookie, never a header or a body. On success " +
                "answers 204 and sets a fresh access_token and refresh_token. The old refresh " +
                "token is not revoked.")
            .Produces(StatusCodes.Status204NoContent)
            .WithProblem(StatusCodes.Status401Unauthorized,
                "A missing, invalid, expired or wrong-kind token, or a user that is gone or not active " +
                $"({Urn}invalid-session).")
            .WithCsrfResponse()
            .WithProblem(StatusCodes.Status429TooManyRequests,
                $"Per-IP refresh rate limit ({Urn}refresh-rate-limit).")
            .WithRetryAfterHeader()
            .WithProblem(StatusCodes.Status503ServiceUnavailable,
                $"The database or token signing is unavailable ({Urn}service-unavailable).");

    public static RouteHandlerBuilder WithLogoutDocumentation(
        this RouteHandlerBuilder builder) =>
        builder
            .WithTags(AuthTag)
            .WithName("Logout")
            .WithSummary("Log out by clearing both auth cookies")
            .WithDescription(
                "Answers 204 and clears access_token and refresh_token, even when they are missing " +
                "or invalid. Tokens already issued stay valid until they expire.")
            .Produces(StatusCodes.Status204NoContent)
            .WithCsrfResponse();

    private static RouteHandlerBuilder WithProblem(
        this RouteHandlerBuilder builder,
        int statusCode,
        string description) =>
        builder
            .Produces<ProblemDocument>(statusCode, ProblemContentType)
            .WithResponseDescription(statusCode, description);

    private static RouteHandlerBuilder WithInvalidRequest(
        this RouteHandlerBuilder builder,
        string description) =>
        builder
            .Produces<HttpValidationProblemDetails>(StatusCodes.Status400BadRequest, ProblemContentType)
            .WithResponseDescription(StatusCodes.Status400BadRequest, description);

    private static RouteHandlerBuilder WithUnsupportedMediaType(this RouteHandlerBuilder builder) =>
        builder
            .Produces(StatusCodes.Status415UnsupportedMediaType)
            .WithResponseDescription(
                StatusCodes.Status415UnsupportedMediaType,
                "Content-Type is not application/json. The body is empty.");

    private static RouteHandlerBuilder WithCsrfResponse(this RouteHandlerBuilder builder) =>
        builder
            .WithProblem(
                StatusCodes.Status403Forbidden,
                $"CSRF check failed ({Urn}csrf-rejected): the Origin is not allowed, or in " +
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
        builder.WithResponse(statusCode, (response, _) => response.Description = description);

    private static RouteHandlerBuilder WithRetryAfterHeader(this RouteHandlerBuilder builder) =>
        builder.WithResponse(StatusCodes.Status429TooManyRequests, (response, _) =>
        {
            response.Headers ??= new Dictionary<string, IOpenApiHeader>();
            response.Headers["Retry-After"] = new OpenApiHeader
            {
                Description = "Seconds to wait before trying again.",
                Schema = new OpenApiSchema { Type = JsonSchemaType.Integer },
            };
        });

    // A status can have one Produces<T> only, so the second body shape is added here.
    private static RouteHandlerBuilder WithMailFailedBody(this RouteHandlerBuilder builder, int statusCode) =>
        builder.AddOpenApiOperationTransformer(async (operation, context, ct) =>
        {
            if (context.Document is not { } document ||
                operation.Responses is null ||
                !operation.Responses.TryGetValue(statusCode.ToString(), out var response) ||
                response.Content is null)
            {
                return;
            }

            const string name = nameof(ConfirmationMailFailedResponse);
            if (document.Components?.Schemas?.ContainsKey(name) != true)
            {
                document.AddComponent(name,
                    await context.GetOrCreateSchemaAsync(typeof(ConfirmationMailFailedResponse), null, ct));
            }

            response.Content["application/json"] = new OpenApiMediaType
            {
                Schema = new OpenApiSchemaReference(name, document),
            };
        });

    private static RouteHandlerBuilder WithResponse(
        this RouteHandlerBuilder builder,
        int statusCode,
        Action<OpenApiResponse, OpenApiOperationTransformerContext> change) =>
        builder.AddOpenApiOperationTransformer((operation, context, _) =>
        {
            if (operation.Responses is not null &&
                operation.Responses.TryGetValue(statusCode.ToString(), out var response) &&
                response is OpenApiResponse concrete)
            {
                change(concrete, context);
            }

            return Task.CompletedTask;
        });
}

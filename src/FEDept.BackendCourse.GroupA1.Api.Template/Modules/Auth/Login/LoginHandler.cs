using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;

public sealed class LoginHandler(
    IUserCredentialsRepository users,
    IPasswordHasher hasher,
    ILoginCompletion completion,
    DummyPasswordHash dummyHash,
    ILoginFailureLimiter limiter,
    IAuthAudit audit)
{
    private const string UnknownUser = "unknown_user";
    private const string BadPassword = "bad_password";
    private const string Inactive = "inactive";

    public async Task<LoginResult> LoginAsync(string? email, string? password, string clientIp, CancellationToken ct)
    {
        var normalizedEmail = EmailNormalizer.Normalize(email);

        IReadOnlyDictionary<string, string[]> errors = LoginValidator.Validate(normalizedEmail, password);
        if (errors.Count > 0)
        {
            audit.Write(LogLevel.Warning, AuthAuditEvents.LoginRejected, AuditFields.InvalidFields(errors.Keys));
            return new LoginResult.InvalidRequest(errors);
        }

        if (limiter.TryReserve(normalizedEmail, clientIp) is { } retryAfter)
        {
            audit.Write(LogLevel.Warning, AuthAuditEvents.LoginFailureLimited,
                new AuditFields(
                UserId: limiter.KnownUser(normalizedEmail, clientIp) is { } known
                    ? known
                    : audit.UnknownUserId(normalizedEmail)));
            return new LoginResult.FailureLimited(retryAfter);
        }

        var failed = false;
        try
        {
            return await CheckAsync(normalizedEmail, password!, clientIp, result => failed = result, ct);
        }
        finally
        {
            if (!failed)
            {
                limiter.Release(normalizedEmail, clientIp);
            }
        }
    }

    private async Task<LoginResult> CheckAsync(
        string normalizedEmail, string password, string clientIp, Action<bool> markFailed, CancellationToken ct)
    {
        LoginUser? user;
        try
        {
            user = await users.FindByEmailAsync(normalizedEmail, ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return Unavailable(e);
        }

        bool passwordValid;
        try
        {
            passwordValid = hasher.Verify(password, user?.PasswordHash ?? dummyHash.Value);
        }
        catch (Exception e)
        {
            return Unavailable(e);
        }

        if (user is null)
        {
            markFailed(true);
            return Failed(UnknownUser, audit.UnknownUserId(normalizedEmail));
        }

        limiter.Identify(normalizedEmail, clientIp, user.Id);

        if (!passwordValid)
        {
            markFailed(true);
            return Failed(BadPassword, user.Id);
        }

        if (user.Status != UserStatus.Active)
        {
            markFailed(true);
            return Failed(Inactive, user.Id);
        }

        return await completion.CompleteAsync(user.Id, ct);
    }

    private LoginResult Failed(string reason, AuditUserId userId)
    {
        audit.Write(LogLevel.Warning, AuthAuditEvents.LoginFailed, new AuditFields(UserId: userId, Reason: reason));
        return new LoginResult.InvalidCredentials();
    }

    private LoginResult Unavailable(Exception e)
    {
        audit.Write(LogLevel.Error, AuthAuditEvents.LoginUnavailable, exception: e);
        return new LoginResult.Unavailable();
    }
}

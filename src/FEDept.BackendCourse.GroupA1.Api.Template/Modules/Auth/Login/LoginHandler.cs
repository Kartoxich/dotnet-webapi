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

        var countsAsFailure = false;
        try
        {
            Checked outcome = await CheckAsync(normalizedEmail, password!, clientIp, ct);
            countsAsFailure = outcome.CountsAsFailure;
            return outcome.Result;
        }
        finally
        {
            if (!countsAsFailure)
            {
                limiter.Release(normalizedEmail, clientIp);
            }
        }
    }

    private sealed record Checked(LoginResult Result, bool CountsAsFailure = false);

    private async Task<Checked> CheckAsync(
        string normalizedEmail, string password, string clientIp, CancellationToken ct)
    {
        LoginUser? user;
        try
        {
            user = await users.FindByEmailAsync(normalizedEmail, ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return new Checked(Unavailable(e));
        }

        bool passwordValid;
        try
        {
            passwordValid = hasher.Verify(password, user?.PasswordHash ?? dummyHash.Value);
        }
        catch (Exception e)
        {
            return new Checked(Unavailable(e));
        }

        if (user is null)
        {
            return new Checked(Failed(UnknownUser, audit.UnknownUserId(normalizedEmail)), CountsAsFailure: true);
        }

        limiter.Identify(normalizedEmail, clientIp, user.Id);

        if (!passwordValid)
        {
            return new Checked(Failed(BadPassword, user.Id), CountsAsFailure: true);
        }

        if (user.Status != UserStatus.Active)
        {
            return new Checked(Failed(Inactive, user.Id), CountsAsFailure: true);
        }

        return new Checked(await completion.CompleteAsync(user.Id, ct));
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

using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;

public sealed class LoginHandler(
    IUserCredentialsRepository users,
    IPasswordHasher hasher,
    ILoginCompletion completion,
    DummyPasswordHash dummyHash,
    IAuthAudit audit)
{
    private const string UnknownUser = "unknown_user";
    private const string BadPassword = "bad_password";
    private const string Inactive = "inactive";

    public async Task<LoginResult> LoginAsync(string? email, string? password, CancellationToken ct)
    {
        var normalizedEmail = EmailNormalizer.Normalize(email);

        IReadOnlyDictionary<string, string[]> errors = LoginValidator.Validate(normalizedEmail, password);
        if (errors.Count > 0)
        {
            audit.Write(LogLevel.Warning, AuthAuditEvents.LoginRejected, AuditFields.InvalidFields(errors.Keys));
            return new LoginResult.InvalidRequest(errors);
        }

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
            passwordValid = hasher.Verify(password!, user?.PasswordHash ?? dummyHash.Value);
        }
        catch (Exception e)
        {
            return Unavailable(e);
        }

        if (user is null)
        {
            return Failed(UnknownUser, audit.UnknownUserId(normalizedEmail));
        }

        if (!passwordValid)
        {
            return Failed(BadPassword, user.Id);
        }

        if (user.Status != UserStatus.Active)
        {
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

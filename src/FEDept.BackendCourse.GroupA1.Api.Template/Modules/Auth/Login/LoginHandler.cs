using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;

public sealed class LoginHandler(
    IUserCredentialsRepository users,
    IPasswordHasher hasher,
    IJwtService jwt,
    DummyPasswordHash dummyHash,
    ILogger<LoginHandler> logger)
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
            logger.LogWarning("{Event}: {Fields}", AuthAuditEvents.LoginRejected, string.Join(",", errors.Keys));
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
            return Failed(UnknownUser, null);
        }

        if (!passwordValid)
        {
            return Failed(BadPassword, user.Id);
        }

        if (user.Status != UserStatus.Active)
        {
            return Failed(Inactive, user.Id);
        }

        return SignTokens(user.Id);
    }

    private LoginResult SignTokens(Guid userId)
    {
        try
        {
            var result = new LoginResult.Success(jwt.IssueAccess(userId), jwt.IssueRefresh(userId));
            logger.LogInformation("{Event}: {UserId}", AuthAuditEvents.LoginSucceeded, userId);
            return result;
        }
        catch (Exception e)
        {
            return Unavailable(e);
        }
    }

    private LoginResult Failed(string reason, Guid? userId)
    {
        logger.LogWarning("{Event}: {Reason} {UserId}", AuthAuditEvents.LoginFailed, reason, userId);
        return new LoginResult.InvalidCredentials();
    }

    private LoginResult Unavailable(Exception e)
    {
        logger.LogError(e, "{Event}", AuthAuditEvents.LoginUnavailable);
        return new LoginResult.Unavailable();
    }
}

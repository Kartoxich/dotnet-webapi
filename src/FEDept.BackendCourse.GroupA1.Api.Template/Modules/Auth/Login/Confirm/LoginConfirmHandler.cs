using System.Security.Cryptography;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using Microsoft.Extensions.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login.Confirm;

public sealed class LoginConfirmHandler(
    ILoginChallenges challenges,
    IUnitOfWork unitOfWork,
    ITokenPairIssuer tokens,
    IOptions<LoginOptions> loginOptions,
    IOptions<CodeOptions> codeOptions,
    TimeProvider time,
    ILogger<LoginConfirmHandler> logger)
{
    private const string Database = "database";
    private const string Signing = "signing";

    private readonly byte[] _key = loginOptions.Value.KeyBytes;
    private readonly TimeSpan _ttl = TimeSpan.FromMinutes(codeOptions.Value.TtlMinutes);
    private readonly int _maxAttempts = codeOptions.Value.MaxAttempts;

    public async Task<LoginConfirmResult> ConfirmAsync(LoginConfirmRequest request, CancellationToken ct)
    {
        if (!LoginConfirmValidator.TryValidate(request, out LoginConfirmInput? input, out var errors))
        {
            logger.LogWarning(
                "{Event}: {Fields}", AuthAuditEvents.LoginConfirmRejected, string.Join(",", errors.Keys));
            return new LoginConfirmResult.InvalidRequest(errors);
        }

        try
        {
            return await unitOfWork.InTransactionAsync(token => ConfirmInTransactionAsync(input, token), ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            logger.LogError(e, "{Event}: {Cause}", AuthAuditEvents.LoginConfirmUnavailable, Database);
            return new LoginConfirmResult.Unavailable();
        }
    }

    private async Task<LoginConfirmResult> ConfirmInTransactionAsync(LoginConfirmInput input, CancellationToken ct)
    {
        LockedAttempt? locked = await challenges.LockAttemptAsync(input.AttemptId, ct);
        if (locked is null)
        {
            return Rejected("unknown_attempt", input.AttemptId);
        }

        (LockedUser user, LoginChallenge attempt) = locked;
        DateTimeOffset now = time.GetUtcNow();

        if (!attempt.IsLive)
        {
            return attempt.ConsumedReason == LoginChallengeConsumedReason.AttemptsExhausted
                ? Exhausted(user.Id, attempt.Id)
                : Rejected("consumed", attempt.Id, user.Id);
        }

        if (attempt.IsExpired(now, _ttl))
        {
            logger.LogWarning(
                "{Event}: {UserId} {AttemptId}", AuthAuditEvents.LoginConfirmExpired, user.Id, attempt.Id);
            return new LoginConfirmResult.InvalidCode();
        }

        if (user.Status != UserStatus.Active)
        {
            attempt.Consume(LoginChallengeConsumedReason.UserInactive, now);
            await unitOfWork.SaveChangesAsync(ct);

            logger.LogWarning(
                "{Event}: {UserId} {AttemptId}", AuthAuditEvents.LoginConfirmUserInactive, user.Id, attempt.Id);
            return new LoginConfirmResult.InvalidCredentials();
        }

        if (input.Method != attempt.Method)
        {
            return Rejected("method_mismatch", attempt.Id, user.Id);
        }

        if (!CryptographicOperations.FixedTimeEquals(input.Protect(_key), attempt.SecretHash))
        {
            return await WrongSecretAsync(attempt, user.Id, now, ct);
        }

        switch (tokens.Issue(user.Id))
        {
            case TokenIssueResult.Issued issued:
                attempt.Consume(LoginChallengeConsumedReason.Confirmed, now);
                await unitOfWork.SaveChangesAsync(ct);

                logger.LogInformation(
                    "{Event}: {UserId} {AttemptId}", AuthAuditEvents.LoginConfirmSucceeded, user.Id, attempt.Id);
                return new LoginConfirmResult.Success(issued.Tokens);

            case TokenIssueResult.Failed failed:
                logger.LogError(failed.Error, "{Event}: {Cause}", AuthAuditEvents.LoginConfirmUnavailable, Signing);
                return new LoginConfirmResult.Unavailable();

            default:
                throw new System.Diagnostics.UnreachableException();
        }
    }

    private async Task<LoginConfirmResult> WrongSecretAsync(
        LoginChallenge attempt, Guid userId, DateTimeOffset now, CancellationToken ct)
    {
        if (attempt.Method == ChallengeMethod.Otp)
        {
            bool exhausted = attempt.RegisterWrongEntry(_maxAttempts, now);
            await unitOfWork.SaveChangesAsync(ct);

            if (exhausted)
            {
                logger.LogWarning(
                    "{Event}: {UserId} {AttemptId}", AuthAuditEvents.LoginConfirmAttemptsExhausted, userId, attempt.Id);
            }
        }

        logger.LogWarning(
            "{Event}: {UserId} {AttemptId}", AuthAuditEvents.LoginConfirmCodeMismatch, userId, attempt.Id);

        return new LoginConfirmResult.InvalidCode();
    }

    private LoginConfirmResult Exhausted(Guid userId, Guid attemptId)
    {
        logger.LogWarning(
            "{Event}: {UserId} {AttemptId}", AuthAuditEvents.LoginConfirmAttemptsExhausted, userId, attemptId);
        return new LoginConfirmResult.AttemptsExhausted();
    }

    private LoginConfirmResult Rejected(string reason, Guid attemptId, Guid? userId = null)
    {
        logger.LogWarning(
            "{Event}: {Reason} {UserId} {AttemptId}", AuthAuditEvents.LoginConfirmRejected, reason, userId, attemptId);
        return new LoginConfirmResult.InvalidCode();
    }
}

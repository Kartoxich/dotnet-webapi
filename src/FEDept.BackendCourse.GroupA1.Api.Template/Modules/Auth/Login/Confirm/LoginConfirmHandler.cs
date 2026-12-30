using System.Security.Cryptography;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;
using Microsoft.Extensions.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login.Confirm;

public sealed class LoginConfirmHandler(
    ILoginChallenges challenges,
    IUnitOfWork unitOfWork,
    ITokenPairIssuer tokens,
    IOptions<LoginOptions> loginOptions,
    TimeProvider time,
    IAuthAudit audit)
{
    private const string Database = "database";
    private const string Signing = "signing";

    private readonly byte[] _key = loginOptions.Value.KeyBytes;

    public async Task<LoginConfirmResult> ConfirmAsync(LoginConfirmRequest request, CancellationToken ct)
    {
        if (!LoginConfirmValidator.TryValidate(request, out LoginConfirmInput? input, out var errors))
        {
            audit.Write(LogLevel.Warning, AuthAuditEvents.LoginConfirmRejected, AuditFields.InvalidFields(errors.Keys));
            return new LoginConfirmResult.InvalidRequest(errors);
        }

        AuditFields known = new(AttemptId: input.AttemptId);
        try
        {
            LoginConfirmResult result = await unitOfWork.InTransactionAsync(async token =>
            {
                LockedAttempt? locked = await challenges.LockAttemptAsync(input.AttemptId, token);
                if (locked is null)
                {
                    return Rejected("unknown_attempt", input.AttemptId);
                }

                known = new AuditFields(
                    UserId: locked.User.Id, Method: locked.Attempt.Method.ToColumn(), AttemptId: locked.Attempt.Id);

                return await DecideAsync(input, locked, token);
            }, ct);

            if (result is LoginConfirmResult.Success)
            {
                audit.Write(LogLevel.Information, AuthAuditEvents.LoginConfirmSucceeded, known);
            }

            return result;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            audit.Write(LogLevel.Error, AuthAuditEvents.LoginConfirmUnavailable, known with { Reason = Database }, e);
            return new LoginConfirmResult.Unavailable();
        }
    }

    private async Task<LoginConfirmResult> DecideAsync(
        LoginConfirmInput input, LockedAttempt locked, CancellationToken ct)
    {
        (LockedUser user, LoginChallenge attempt) = locked;
        DateTimeOffset now = time.GetUtcNow();

        if (!attempt.IsLive)
        {
            return attempt.ConsumedReason == LoginChallengeConsumedReason.AttemptsExhausted
                ? Exhausted(user.Id, attempt)
                : Rejected("consumed", attempt.Id, user.Id, attempt.Method);
        }

        if (attempt.IsExpired(now, ChallengeRules.Lifetime))
        {
            audit.Write(
                LogLevel.Warning, AuthAuditEvents.LoginConfirmExpired,
                new AuditFields(Method: attempt.Method.ToColumn(), UserId: user.Id, AttemptId: attempt.Id));
            return new LoginConfirmResult.InvalidCode();
        }

        if (user.Status != UserStatus.Active)
        {
            attempt.Consume(LoginChallengeConsumedReason.UserInactive, now);
            await unitOfWork.SaveChangesAsync(ct);

            audit.Write(
                LogLevel.Warning, AuthAuditEvents.LoginConfirmUserInactive,
                new AuditFields(Method: attempt.Method.ToColumn(), UserId: user.Id, AttemptId: attempt.Id));
            return new LoginConfirmResult.InvalidCredentials();
        }

        if (input.Method != attempt.Method)
        {
            return Rejected("method_mismatch", attempt.Id, user.Id, attempt.Method);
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

                return new LoginConfirmResult.Success(issued.Tokens);

            case TokenIssueResult.Failed failed:
                audit.Write(
                    LogLevel.Error, AuthAuditEvents.LoginConfirmUnavailable,
                    new AuditFields(Method: attempt.Method.ToColumn(), UserId: user.Id, AttemptId: attempt.Id, Reason: Signing), failed.Error);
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
            bool exhausted = attempt.RegisterWrongEntry(ChallengeRules.MaxAttempts, now);
            await unitOfWork.SaveChangesAsync(ct);

            if (exhausted)
            {
                audit.Write(
                    LogLevel.Warning, AuthAuditEvents.LoginConfirmAttemptsExhausted,
                    new AuditFields(Method: attempt.Method.ToColumn(), UserId: userId, AttemptId: attempt.Id));
            }
        }

        audit.Write(
            LogLevel.Warning, AuthAuditEvents.LoginConfirmCodeMismatch,
            new AuditFields(Method: attempt.Method.ToColumn(), UserId: userId, AttemptId: attempt.Id));

        return new LoginConfirmResult.InvalidCode();
    }

    private LoginConfirmResult Exhausted(Guid userId, LoginChallenge attempt)
    {
        audit.Write(
            LogLevel.Warning, AuthAuditEvents.LoginConfirmAttemptsExhausted,
            new AuditFields(UserId: userId, Method: attempt.Method.ToColumn(), AttemptId: attempt.Id));
        return new LoginConfirmResult.AttemptsExhausted();
    }

    private LoginConfirmResult Rejected(string reason, Guid attemptId, Guid? userId = null, ChallengeMethod? method = null)
    {
        audit.Write(
            LogLevel.Warning, AuthAuditEvents.LoginConfirmRejected,
            new AuditFields(
                UserId: userId, Method: method?.ToColumn(), AttemptId: attemptId, Reason: reason));
        return new LoginConfirmResult.InvalidCode();
    }
}

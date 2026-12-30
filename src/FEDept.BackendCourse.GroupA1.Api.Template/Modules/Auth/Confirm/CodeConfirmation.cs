using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;
using Microsoft.Extensions.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

public sealed class CodeConfirmation(
    IRegistrationChallenges challenges,
    AttemptConfirmation attemptConfirmation,
    IUnitOfWork unitOfWork,
    IOptions<CodeOptions> codeOptions,
    TimeProvider time,
    IAuthAudit audit) : IConfirmationStrategy
{
    private static readonly string Method = ChallengeMethod.Otp.ToColumn();

    private readonly CodeOptions _codeOptions = codeOptions.Value;

    public async Task<ConfirmResult> ConfirmAsync(ConfirmRequest request, CancellationToken ct)
    {
        if (request.AttemptId is not { } attemptId)
        {
            audit.Write(LogLevel.Warning, AuthAuditEvents.ConfirmRejected,
                new AuditFields(Method: Method, Reason: "missing_attempt_id"));
            return new ConfirmResult.InvalidCode();
        }

        return await attemptConfirmation.ConfirmAsync(
            ChallengeMethod.Otp, token => CheckAsync(attemptId, request.Code, token), ct);
    }

    private async Task<ConfirmCheck> CheckAsync(Guid attemptId, string? submitted, CancellationToken ct)
    {
        LockedRegistrationAttempt? locked = await challenges.LockAttemptAsync(attemptId, ct);
        if (locked is not { Attempt.Method: ChallengeMethod.Otp })
        {
            return NoLiveAttempt(attemptId);
        }

        RegistrationChallenge attempt = locked.Attempt;

        if (attempt.Attempts >= ChallengeRules.MaxAttempts)
        {
            audit.Write(LogLevel.Warning, AuthAuditEvents.ConfirmAttemptsExhausted,
                new AuditFields(Method: Method, UserId: attempt.UserId, AttemptId: attempt.Id));
            return new ConfirmCheck.Rejected(new ConfirmResult.AttemptsExhausted());
        }

        DateTimeOffset now = time.GetUtcNow();
        if (!attempt.IsLive || attempt.IsExpired(now))
        {
            return NoLiveAttempt(attemptId);
        }

        if (submitted is { } code && CodeProtector.Matches(code, _codeOptions.KeyBytes, attempt.SecretHash))
        {
            return new ConfirmCheck.Matched(locked);
        }

        bool usedUp = attempt.RegisterWrongEntry(ChallengeRules.MaxAttempts, now);
        await unitOfWork.SaveChangesAsync(ct);

        audit.Write(LogLevel.Warning,
            usedUp ? AuthAuditEvents.ConfirmAttemptsExhausted : AuthAuditEvents.ConfirmCodeMismatch,
            new AuditFields(Method: Method, UserId: attempt.UserId, AttemptId: attempt.Id,
                Reason: usedUp ? "limit_reached" : null));

        // The last wrong code is still a wrong code; only the next request is "exhausted".
        return new ConfirmCheck.Rejected(new ConfirmResult.InvalidCode());
    }

    private ConfirmCheck NoLiveAttempt(Guid attemptId)
    {
        audit.Write(LogLevel.Warning, AuthAuditEvents.ConfirmRejected,
            new AuditFields(Method: Method, AttemptId: attemptId, Reason: "no_live_attempt"));
        return new ConfirmCheck.Rejected(new ConfirmResult.InvalidCode());
    }
}

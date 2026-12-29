using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using Microsoft.Extensions.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

public sealed class CodeConfirmation(
    IChallengeAttempts challenges,
    IAttemptConfirmation attemptConfirmation,
    IOptions<CodeOptions> codeOptions,
    IAuthAudit audit) : IConfirmationStrategy
{
    private readonly CodeOptions _codeOptions = codeOptions.Value;

    public async Task<ConfirmResult> ConfirmAsync(ConfirmRequest request, CancellationToken ct)
    {
        if (request.AttemptId is not { } attemptId)
        {
            audit.Write(LogLevel.Warning, AuthAuditEvents.ConfirmRejected, new AuditFields(Method: ChallengeMethod.Otp.ToColumn(), Reason: "missing_attempt_id"));
            return new ConfirmResult.InvalidCode();
        }

        AttemptInfo? attempt = await challenges.FindForCodeAsync(attemptId, _codeOptions.MaxAttempts, ct);
        if (attempt is null)
        {
            audit.Write(LogLevel.Warning, AuthAuditEvents.ConfirmRejected,
                new AuditFields(Method: ChallengeMethod.Otp.ToColumn(), AttemptId: attemptId, Reason: "no_live_attempt"));
            return new ConfirmResult.InvalidCode();
        }

        if (attempt.Attempts >= _codeOptions.MaxAttempts)
        {
            audit.Write(LogLevel.Warning, AuthAuditEvents.ConfirmAttemptsExhausted,
                new AuditFields(Method: ChallengeMethod.Otp.ToColumn(), UserId: attempt.UserId, AttemptId: attempt.Id));
            return new ConfirmResult.AttemptsExhausted();
        }

        if (request.Code is not { } code
            || !CodeProtector.Matches(code, _codeOptions.KeyBytes, attempt.SecretHash))
        {
            return await ChargeWrongAttemptAsync(attempt, ct);
        }

        return await attemptConfirmation.ConfirmAsync(attempt, ChallengeMethod.Otp, ct);
    }

    private async Task<ConfirmResult> ChargeWrongAttemptAsync(AttemptInfo attempt, CancellationToken ct)
    {
        if (!await challenges.RegisterWrongAttemptAsync(attempt.Id, _codeOptions.MaxAttempts, ct))
        {
            audit.Write(LogLevel.Warning, AuthAuditEvents.ConfirmCodeMismatch,
                new AuditFields(Method: ChallengeMethod.Otp.ToColumn(), UserId: attempt.UserId, AttemptId: attempt.Id, Reason: "charge_lost"));
            return new ConfirmResult.InvalidCode();
        }

        if (attempt.Attempts + 1 >= _codeOptions.MaxAttempts)
        {
            audit.Write(LogLevel.Warning, AuthAuditEvents.ConfirmAttemptsExhausted,
                new AuditFields(Method: ChallengeMethod.Otp.ToColumn(), UserId: attempt.UserId, AttemptId: attempt.Id, Reason: "limit_reached"));
            // The last wrong code is still a wrong code; only the next request is "exhausted".
            return new ConfirmResult.InvalidCode();
        }

        audit.Write(LogLevel.Warning, AuthAuditEvents.ConfirmCodeMismatch,
            new AuditFields(Method: ChallengeMethod.Otp.ToColumn(), UserId: attempt.UserId, AttemptId: attempt.Id));
        return new ConfirmResult.InvalidCode();
    }
}

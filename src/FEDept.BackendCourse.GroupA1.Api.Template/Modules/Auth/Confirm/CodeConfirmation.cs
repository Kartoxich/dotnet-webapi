using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using Microsoft.Extensions.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

public sealed class CodeConfirmation(
    IChallengeAttempts challenges,
    IAttemptConfirmation attemptConfirmation,
    IOptions<CodeOptions> codeOptions,
    ILogger<CodeConfirmation> logger) : IConfirmationStrategy
{
    private readonly CodeOptions _codeOptions = codeOptions.Value;

    public async Task<ConfirmResult> ConfirmAsync(ConfirmRequest request, CancellationToken ct)
    {
        if (request.AttemptId is not { } attemptId)
        {
            logger.LogWarning("{Event}: code request without an attempt id", AuthAuditEvents.ConfirmRejected);
            return new ConfirmResult.InvalidCode();
        }

        AttemptInfo? attempt = await challenges.FindLiveAsync(attemptId, ct);
        if (attempt is null)
        {
            logger.LogWarning("{Event}: no live attempt for the id", AuthAuditEvents.ConfirmRejected);
            return new ConfirmResult.InvalidCode();
        }

        if (attempt.Attempts >= _codeOptions.MaxAttempts)
        {
            logger.LogWarning("{Event}", AuthAuditEvents.ConfirmAttemptsExhausted);
            return new ConfirmResult.AttemptsExhausted();
        }

        if (request.Code is not { } code
            || !CodeProtector.Matches(code, _codeOptions.KeyBytes, attempt.SecretHash))
        {
            return await ChargeWrongAttemptAsync(attempt, ct);
        }

        return await attemptConfirmation.ConfirmAsync(attempt, ct);
    }

    private async Task<ConfirmResult> ChargeWrongAttemptAsync(AttemptInfo attempt, CancellationToken ct)
    {
        if (!await challenges.RegisterWrongAttemptAsync(attempt.Id, _codeOptions.MaxAttempts, ct))
        {
            logger.LogWarning("{Event}: attempt charge lost", AuthAuditEvents.ConfirmCodeMismatch);
            return new ConfirmResult.InvalidCode();
        }

        if (attempt.Attempts + 1 >= _codeOptions.MaxAttempts)
        {
            logger.LogWarning("{Event}: attempt limit reached, challenge consumed", AuthAuditEvents.ConfirmAttemptsExhausted);
            return new ConfirmResult.AttemptsExhausted();
        }

        logger.LogWarning("{Event}", AuthAuditEvents.ConfirmCodeMismatch);
        return new ConfirmResult.InvalidCode();
    }
}

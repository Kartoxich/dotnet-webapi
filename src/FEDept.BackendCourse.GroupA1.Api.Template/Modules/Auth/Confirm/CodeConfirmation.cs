using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using Microsoft.Extensions.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

public sealed class CodeConfirmation(
    IChallengeRepository challenges,
    AttemptConfirmation attemptConfirmation,
    IOptions<CodeOptions> codeOptions,
    ILogger<CodeConfirmation> logger) : IConfirmationStrategy
{
    private readonly CodeOptions _codeOptions = codeOptions.Value;

    public async Task<ConfirmResult> ConfirmAsync(ConfirmRequest request, CancellationToken ct)
    {
        AttemptInfo? attempt = await challenges.FindLiveAsync(request.AttemptId!.Value, ct);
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

        if (!CodeProtector.Matches(request.Code!, _codeOptions.KeyBytes, attempt.SecretHash))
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

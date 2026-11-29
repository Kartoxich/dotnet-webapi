using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;
using Microsoft.Extensions.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

public sealed class ConfirmHandler(
    IUserActivationRepository users,
    IChallengeRepository challenges,
    IUnitOfWork unitOfWork,
    IOptions<CodeOptions> codeOptions,
    ILogger<ConfirmHandler> logger)
{
    private readonly CodeOptions _codeOptions = codeOptions.Value;

    public async Task<ConfirmResult> ConfirmAsync(
        Guid? attemptId, string? code, string? token, CancellationToken ct)
    {
        if (ConfirmValidator.Validate(attemptId, code, token) is { } errors)
        {
            logger.LogWarning("{Event}: {Fields}", AuthAuditEvents.ConfirmRejected, string.Join(",", errors.Keys));
            return ConfirmResult.InvalidRequest(errors);
        }

        return token is not null
            ? await ConfirmByTokenAsync(token, ct)
            : await ConfirmByCodeAsync(attemptId, code!, ct);
    }

    private async Task<ConfirmResult> ConfirmByTokenAsync(string token, CancellationToken ct)
    {
        byte[]? raw = ConfirmationToken.Decode(token);
        if (raw is null)
        {
            logger.LogWarning("{Event}: malformed token", AuthAuditEvents.ConfirmRejected);
            return ConfirmResult.InvalidCode;
        }

        AttemptInfo? attempt = await challenges.FindLiveBySecretHashAsync(
            CodeProtector.ProtectBytes(raw, _codeOptions.KeyBytes), ct);

        if (attempt is null)
        {
            logger.LogWarning("{Event}: no live attempt for the token", AuthAuditEvents.ConfirmRejected);
            return ConfirmResult.InvalidCode;
        }

        return await unitOfWork.InTransactionAsync(ct => ConfirmAttemptAsync(attempt, ct), ct);
    }

    private async Task<ConfirmResult> ConfirmByCodeAsync(
        Guid? attemptId, string code, CancellationToken ct)
    {
        AttemptInfo? attempt = await challenges.FindLiveAsync(attemptId!.Value, ct);
        if (attempt is null)
        {
            logger.LogWarning("{Event}: no live attempt for the id", AuthAuditEvents.ConfirmRejected);
            return ConfirmResult.InvalidCode;
        }

        if (attempt.Attempts >= _codeOptions.MaxAttempts)
        {
            logger.LogWarning("{Event}", AuthAuditEvents.ConfirmAttemptsExhausted);
            return ConfirmResult.AttemptsExhausted;
        }

        if (!CodeProtector.Matches(code, _codeOptions.KeyBytes, attempt.SecretHash))
        {
            return await ChargeWrongAttemptAsync(attempt, ct);
        }

        return await unitOfWork.InTransactionAsync(ct => ConfirmAttemptAsync(attempt, ct), ct);
    }

    private async Task<ConfirmResult> ChargeWrongAttemptAsync(AttemptInfo attempt, CancellationToken ct)
    {
        if (!await challenges.RegisterWrongAttemptAsync(attempt.Id, _codeOptions.MaxAttempts, ct))
        {
            logger.LogWarning("{Event}: attempt charge lost", AuthAuditEvents.ConfirmCodeMismatch);
            return ConfirmResult.InvalidCode;
        }

        if (attempt.Attempts + 1 >= _codeOptions.MaxAttempts)
        {
            logger.LogWarning("{Event}: attempt limit reached, challenge consumed", AuthAuditEvents.ConfirmAttemptsExhausted);
            return ConfirmResult.AttemptsExhausted;
        }

        logger.LogWarning("{Event}", AuthAuditEvents.ConfirmCodeMismatch);
        return ConfirmResult.InvalidCode;
    }

    private async Task<ConfirmResult> ConfirmAttemptAsync(AttemptInfo attempt, CancellationToken ct)
    {
        ConfirmedUser? activated = await users.TryMarkActiveAsync(attempt.UserId, ct);
        if (activated is null)
        {
            logger.LogWarning("{Event}: activation lost", AuthAuditEvents.ConfirmRejected);
            return ConfirmResult.InvalidCode;
        }

        if (!await challenges.TryMarkConsumedAsync(attempt.Id, ct))
        {
            logger.LogWarning("{Event}: consume lost", AuthAuditEvents.ConfirmRejected);
            return ConfirmResult.InvalidCode;
        }

        await unitOfWork.SaveChangesAsync(ct);
        logger.LogInformation("{Event}: {UserId}", AuthAuditEvents.ConfirmSucceeded, activated.Id);
        return ConfirmResult.Success(activated.Id, activated.Email);
    }
}

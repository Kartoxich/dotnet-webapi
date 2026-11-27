using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;
using Microsoft.Extensions.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

public sealed class ConfirmHandler(
    IUserRepository users,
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
            logger.LogWarning("Confirm rejected: {Fields}", string.Join(",", errors.Keys));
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
            logger.LogWarning("Confirm: token is not a valid encoding");
            return ConfirmResult.InvalidCode;
        }

        AttemptInfo? attempt = await challenges.FindLiveBySecretHashAsync(
            CodeProtector.ProtectBytes(raw, _codeOptions.KeyBytes), ct);

        if (attempt is null)
        {
            logger.LogWarning("Confirm: no live attempt for the given token");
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
            logger.LogWarning("Confirm: no live attempt for the given id");
            return ConfirmResult.InvalidCode;
        }

        if (attempt.Attempts >= _codeOptions.MaxAttempts)
        {
            logger.LogWarning("Confirm: too many attempts");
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
            logger.LogWarning("Confirm: attempt charge lost");
            return ConfirmResult.InvalidCode;
        }

        if (attempt.Attempts + 1 >= _codeOptions.MaxAttempts)
        {
            logger.LogWarning("Confirm: attempt limit reached, challenge consumed");
            return ConfirmResult.AttemptsExhausted;
        }

        logger.LogWarning("Confirm: code mismatch");
        return ConfirmResult.InvalidCode;
    }

    private async Task<ConfirmResult> ConfirmAttemptAsync(AttemptInfo attempt, CancellationToken ct)
    {
        ConfirmedUser? activated = await users.TryMarkActiveAsync(attempt.UserId, ct);
        if (activated is null)
        {
            logger.LogWarning("Confirm: activation lost");
            return ConfirmResult.InvalidCode;
        }

        if (!await challenges.TryMarkConsumedAsync(attempt.Id, ct))
        {
            logger.LogWarning("Confirm: consume lost");
            return ConfirmResult.InvalidCode;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return ConfirmResult.Success(activated.Id, activated.Email);
    }
}

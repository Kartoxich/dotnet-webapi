using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

public sealed class AttemptConfirmation(
    IUserActivationRepository users,
    IChallengeAttempts challenges,
    IUnitOfWork unitOfWork,
    ILogger<AttemptConfirmation> logger) : IAttemptConfirmation
{
    public Task<ConfirmResult> ConfirmAsync(AttemptInfo attempt, CancellationToken ct) =>
        unitOfWork.InTransactionAsync(token => ActivateAndConsumeAsync(attempt, token), ct);

    private async Task<ConfirmResult> ActivateAndConsumeAsync(AttemptInfo attempt, CancellationToken ct)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;

        ConfirmedUser? activated = await users.TryMarkActiveAsync(attempt.UserId, now, ct);
        if (activated is null)
        {
            logger.LogWarning("{Event}: activation lost", AuthAuditEvents.ConfirmRejected);
            return new ConfirmResult.InvalidCode();
        }

        if (!await challenges.TryMarkConsumedAsync(attempt.Id, ct))
        {
            logger.LogWarning("{Event}: consume lost", AuthAuditEvents.ConfirmRejected);
            return new ConfirmResult.InvalidCode();
        }

        await unitOfWork.SaveChangesAsync(ct);
        logger.LogInformation("{Event}: {UserId}", AuthAuditEvents.ConfirmSucceeded, activated.Id);
        return new ConfirmResult.Succeeded(activated.Id, activated.Email);
    }
}

using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

public sealed class AttemptConfirmation(
    IUserActivationRepository users,
    IChallengeAttempts challenges,
    IUnitOfWork unitOfWork,
    IAuthAudit audit) : IAttemptConfirmation
{
    public Task<ConfirmResult> ConfirmAsync(AttemptInfo attempt, CancellationToken ct) =>
        unitOfWork.InTransactionAsync(token => ActivateAndConsumeAsync(attempt, token), ct);

    private async Task<ConfirmResult> ActivateAndConsumeAsync(AttemptInfo attempt, CancellationToken ct)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;

        ConfirmedUser? activated = await users.TryMarkActiveAsync(attempt.UserId, now, ct);
        if (activated is null)
        {
            audit.Write(LogLevel.Warning, AuthAuditEvents.ConfirmRejected,
                new AuditFields(UserId: attempt.UserId, AttemptId: attempt.Id, Reason: "activation_lost"));
            return new ConfirmResult.InvalidCode();
        }

        if (!await challenges.TryMarkConsumedAsync(attempt.Id, ct))
        {
            audit.Write(LogLevel.Warning, AuthAuditEvents.ConfirmRejected,
                new AuditFields(UserId: attempt.UserId, AttemptId: attempt.Id, Reason: "consume_lost"));
            return new ConfirmResult.InvalidCode();
        }

        await unitOfWork.SaveChangesAsync(ct);
        audit.Write(LogLevel.Information, AuthAuditEvents.ConfirmSucceeded,
            new AuditFields(UserId: activated.Id, AttemptId: attempt.Id));
        return new ConfirmResult.Succeeded(activated.Id, activated.Email);
    }
}

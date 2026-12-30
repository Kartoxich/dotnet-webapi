using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

/// Checks a secret and activates the user in one transaction.
public sealed class AttemptConfirmation(
    IUserRegistrationRepository users,
    IUnitOfWork unitOfWork,
    TimeProvider time,
    IAuthAudit audit)
{
    public async Task<ConfirmResult> ConfirmAsync(
        ChallengeMethod method, Func<CancellationToken, Task<ConfirmCheck>> check, CancellationToken ct)
    {
        (ConfirmResult result, Guid attemptId) = await unitOfWork.InTransactionAsync(async token =>
            await check(token) switch
            {
                ConfirmCheck.Matched matched => (
                    await ActivateAndConsumeAsync(matched.Locked, method, token), matched.Locked.Attempt.Id),
                ConfirmCheck.Rejected rejected => (rejected.Result, Guid.Empty),
                _ => throw new InvalidOperationException("Unknown confirm check."),
            }, ct);

        if (result is ConfirmResult.Succeeded succeeded)
        {
            audit.Write(LogLevel.Information, AuthAuditEvents.ConfirmSucceeded,
                new AuditFields(UserId: succeeded.Id, Method: method.ToColumn(), AttemptId: attemptId));
        }

        return result;
    }

    private async Task<ConfirmResult> ActivateAndConsumeAsync(
        LockedRegistrationAttempt locked, ChallengeMethod method, CancellationToken ct)
    {
        DateTimeOffset now = time.GetUtcNow();

        ConfirmedUser? activated = await users.TryMarkActiveAsync(locked.User.Id, now, ct);
        if (activated is null)
        {
            audit.Write(LogLevel.Warning, AuthAuditEvents.ConfirmRejected, new AuditFields(
                UserId: locked.User.Id, Method: method.ToColumn(), AttemptId: locked.Attempt.Id, Reason: "activation_lost"));
            return new ConfirmResult.InvalidCode();
        }

        locked.Attempt.Consume(now);
        await unitOfWork.SaveChangesAsync(ct);

        return new ConfirmResult.Succeeded(activated.Id, activated.Email);
    }
}

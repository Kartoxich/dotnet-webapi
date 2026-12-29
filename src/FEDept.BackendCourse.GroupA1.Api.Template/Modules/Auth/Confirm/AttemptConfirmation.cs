using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

public sealed class AttemptConfirmation(
    IUserActivationRepository users,
    IChallengeAttempts challenges,
    IUnitOfWork unitOfWork,
    IAuthAudit audit) : IAttemptConfirmation
{
    private sealed class AttemptLostException : Exception;

    public async Task<ConfirmResult> ConfirmAsync(AttemptInfo attempt, ChallengeMethod method, CancellationToken ct)
    {
        try
        {
            ConfirmResult result = await unitOfWork.InTransactionAsync(
                token => ActivateAndConsumeAsync(attempt, method.ToColumn(), token), ct);

            if (result is ConfirmResult.Succeeded succeeded)
            {
                audit.Write(LogLevel.Information, AuthAuditEvents.ConfirmSucceeded,
                    new AuditFields(UserId: succeeded.Id, Method: method.ToColumn(), AttemptId: attempt.Id));
            }

            return result;
        }
        catch (AttemptLostException)
        {
            audit.Write(LogLevel.Warning, AuthAuditEvents.ConfirmRejected, new AuditFields(
                UserId: attempt.UserId, Method: method.ToColumn(), AttemptId: attempt.Id, Reason: "consume_lost"));
            return new ConfirmResult.InvalidCode();
        }
    }

    private async Task<ConfirmResult> ActivateAndConsumeAsync(AttemptInfo attempt, string method, CancellationToken ct)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;

        ConfirmedUser? activated = await users.TryMarkActiveAsync(attempt.UserId, now, ct);
        if (activated is null)
        {
            audit.Write(LogLevel.Warning, AuthAuditEvents.ConfirmRejected,
                new AuditFields(UserId: attempt.UserId, Method: method, AttemptId: attempt.Id, Reason: "activation_lost"));
            return new ConfirmResult.InvalidCode();
        }

        if (!await challenges.TryMarkConsumedAsync(attempt.Id, attempt.SecretHash, ct))
        {
            throw new AttemptLostException();
        }

        await unitOfWork.SaveChangesAsync(ct);
        return new ConfirmResult.Succeeded(activated.Id, activated.Email);
    }
}

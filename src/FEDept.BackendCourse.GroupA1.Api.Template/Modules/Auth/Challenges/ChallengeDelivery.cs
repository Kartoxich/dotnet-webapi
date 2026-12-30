using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;
using Microsoft.Extensions.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Challenges;

public sealed class ChallengeDelivery(
    IRegistrationChallenges challenges,
    ConfirmationMailer mailer,
    IUnitOfWork unitOfWork,
    IOptions<CodeOptions> codeOptions,
    IOptions<RegistrationOptions> registrationOptions,
    TimeProvider time,
    IAuthAudit audit) : IChallengeDelivery
{
    private readonly CodeOptions _codeOptions = codeOptions.Value;
    private readonly RegistrationOptions _registrationOptions = registrationOptions.Value;

    public async Task<ChallengeDeliveryResult> DeliverAsync(
        Guid userId, string email, TimeSpan cooldown, CancellationToken ct,
        Func<CancellationToken, Task>? beforeIssue = null)
    {
        ChallengeMethod method = ChallengeMethodExtensions.FromColumn(_registrationOptions.Method);

        (ChallengeIssuance issuance, string secret) =
            ConfirmationChallenge.New(method, _codeOptions.KeyBytes, ChallengeRules.Lifetime, time);

        IssuedChallenge issued = await unitOfWork.InTransactionAsync(async token =>
        {
            if (beforeIssue is not null)
            {
                await beforeIssue(token);
            }

            IssuedChallenge result = await IssueAsync(userId, issuance, cooldown, token);
            if (result.Outcome == CodeIssue.Issued)
            {
                await unitOfWork.SaveChangesAsync(token);
            }

            return result;
        }, ct);

        if (issued.Outcome == CodeIssue.NotPending)
        {
            return new ChallengeDeliveryResult.NotPending();
        }

        if (issued.Outcome == CodeIssue.Throttled)
        {
            audit.Write(LogLevel.Information, AuthAuditEvents.ConfirmationThrottled, new AuditFields(UserId: userId));
            return new ChallengeDeliveryResult.Throttled(issued.Wait ?? ChallengeRules.ResendCooldown);
        }

        var message = new ConfirmationMessage(
            email,
            ConfirmationPurpose.Registration,
            method,
            secret,
            ChallengeRules.Lifetime,
            new ConfirmationTicket(method, issued.AttemptId, issuance.ExpiresAt,
                ChallengeRules.Lifetime, ChallengeRules.ResendCooldown));

        return await mailer.TrySendAsync(userId, message, ct)
            ? new ChallengeDeliveryResult.Sent(message.Ticket)
            : new ChallengeDeliveryResult.MailFailed();
    }

    private async Task<IssuedChallenge> IssueAsync(
        Guid userId, ChallengeIssuance issuance, TimeSpan cooldown, CancellationToken ct)
    {
        LockedRegistration? locked = await challenges.LockForUserAsync(userId, ct);
        if (locked is not { User.Status: UserStatus.Pending })
        {
            return new IssuedChallenge(CodeIssue.NotPending, Guid.Empty);
        }

        RegistrationChallenge? latest = locked.Latest;

        if (latest is not null && latest.LastSentAt + cooldown > issuance.IssuedAt)
        {
            return new IssuedChallenge(
                CodeIssue.Throttled, latest.Id, latest.LastSentAt + cooldown - issuance.IssuedAt);
        }

        if (latest is { IsLive: true })
        {
            latest.Replace(issuance);
            return new IssuedChallenge(CodeIssue.Issued, latest.Id);
        }

        challenges.Add(RegistrationChallenge.Start(userId, issuance));
        return new IssuedChallenge(CodeIssue.Issued, issuance.Id);
    }
}

using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;
using Microsoft.Extensions.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Challenges;

public sealed class ChallengeDelivery(
    IChallengeIssuer challenges,
    IConfirmationMailer mailer,
    IOptions<CodeOptions> codeOptions,
    IOptions<ResendOptions> resendOptions,
    IOptions<RegistrationOptions> registrationOptions,
    TimeProvider time,
    ILogger<ChallengeDelivery> logger) : IChallengeDelivery
{
    private readonly CodeOptions _codeOptions = codeOptions.Value;
    private readonly ResendOptions _resendOptions = resendOptions.Value;
    private readonly RegistrationOptions _registrationOptions = registrationOptions.Value;

    public async Task<ChallengeDeliveryResult> DeliverAsync(
        Guid userId, string email, TimeSpan cooldown, CancellationToken ct)
    {
        ChallengeMethod method = ChallengeMethodExtensions.FromColumn(_registrationOptions.Method);
        TimeSpan ttl = TimeSpan.FromMinutes(_codeOptions.TtlMinutes);
        TimeSpan resendAfter = TimeSpan.FromSeconds(_resendOptions.CooldownSeconds);

        (ChallengeIssuance issuance, string secret) =
            ConfirmationChallenge.New(method, _codeOptions.KeyBytes, ttl, time);

        IssuedChallenge issued = await challenges.IssueAsync(userId, issuance, cooldown, ct);

        if (issued.Outcome == CodeIssue.Throttled)
        {
            logger.LogInformation(
                "{Event}: {UserId} throttled for {Seconds}s",
                AuthAuditEvents.ConfirmationThrottled, userId, (int)resendAfter.TotalSeconds);
            return new ChallengeDeliveryResult.Throttled(resendAfter);
        }

        var message = new ConfirmationMessage(
            email,
            ConfirmationPurpose.Registration,
            method,
            secret,
            ttl,
            new ConfirmationTicket(method, issued.AttemptId, issuance.ExpiresAt, ttl, resendAfter));

        return await mailer.TrySendAsync(userId, message, ct)
            ? new ChallengeDeliveryResult.Sent(message.Ticket)
            : new ChallengeDeliveryResult.MailFailed();
    }
}

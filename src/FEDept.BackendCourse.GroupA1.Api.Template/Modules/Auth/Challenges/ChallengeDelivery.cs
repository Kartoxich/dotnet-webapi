using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;
using Microsoft.Extensions.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Challenges;

public sealed class ChallengeDelivery(
    IChallengeIssuer challenges,
    IEmailSender emailSender,
    IOptions<CodeOptions> codeOptions,
    IOptions<ResendOptions> resendOptions,
    IOptions<RegistrationOptions> registrationOptions,
    ILogger<ChallengeDelivery> logger) : IChallengeDelivery
{
    private readonly CodeOptions _codeOptions = codeOptions.Value;
    private readonly ResendOptions _resendOptions = resendOptions.Value;
    private readonly RegistrationOptions _registrationOptions = registrationOptions.Value;

    public async Task<ChallengeDeliveryResult> DeliverAsync(
        Guid userId, string email, TimeSpan cooldown, CancellationToken ct)
    {
        ChallengeMethod method = ChallengeMethodExtensions.FromColumn(_registrationOptions.Method);

        (ChallengeIssuance issuance, string secret, TimeSpan ttl, TimeSpan resendAfter) =
            ConfirmationChallenge.New(method, _codeOptions, _resendOptions);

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
            method,
            secret,
            ttl,
            new ConfirmationTicket(method, issued.AttemptId, issuance.ExpiresAt, ttl, resendAfter));

        try
        {
            await emailSender.SendConfirmationAsync(message, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "{Event}: {UserId}", AuthAuditEvents.ConfirmationMailFailed, userId);
            return new ChallengeDeliveryResult.MailFailed();
        }

        logger.LogInformation(
            "{Event}: {Method} to {UserId}",
            AuthAuditEvents.ConfirmationSent, method.ToColumn(), userId);

        return new ChallengeDeliveryResult.Sent(message.Ticket);
    }
}

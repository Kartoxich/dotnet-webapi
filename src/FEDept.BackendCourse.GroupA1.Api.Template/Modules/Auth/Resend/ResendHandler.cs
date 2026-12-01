using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;
using Microsoft.Extensions.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Resend;

public sealed class ResendHandler(
    IUserLookupRepository users,
    IChallengeRepository challenges,
    IEmailSender emailSender,
    IUnitOfWork unitOfWork,
    IOptions<CodeOptions> codeOptions,
    IOptions<ResendOptions> resendOptions,
    IOptions<RegistrationOptions> registrationOptions,
    ILogger<ResendHandler> logger)
{
    private readonly CodeOptions _codeOptions = codeOptions.Value;
    private readonly ResendOptions _resendOptions = resendOptions.Value;
    private readonly RegistrationOptions _registrationOptions = registrationOptions.Value;

    public async Task<ResendResult> ResendAsync(string? email, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            logger.LogWarning("{Event}: {Fields}", AuthAuditEvents.ResendRejected, "email");
            return new ResendResult.InvalidRequest(new Dictionary<string, string[]>
            {
                ["email"] = ["A value is required."],
            });
        }

        var normalized = EmailNormalizer.Normalize(email);

        Guid? userId = await users.FindPendingIdByEmailAsync(normalized, ct);
        if (userId is null)
        {
            logger.LogInformation("{Event}: no pending account", AuthAuditEvents.ResendRejected);
            return new ResendResult.Accepted(null);
        }

        ChallengeMethod method = ConfirmationChallenge.FromConfig(_registrationOptions.Method);

        (ChallengeIssuance issuance, string secret, TimeSpan ttl, TimeSpan resendAfter) =
            ConfirmationChallenge.New(method, _codeOptions, _resendOptions);

        IssuedChallenge issued = await challenges.IssueAsync(
            userId.Value, issuance, resendAfter, ct);

        if (issued.Outcome == CodeIssue.Throttled)
        {
            logger.LogInformation("{Event}: {UserId}", AuthAuditEvents.ResendThrottled, userId);
            return new ResendResult.Throttled(resendAfter);
        }

        var message = new ConfirmationMessage(normalized, method, secret, ttl);

        try
        {
            await emailSender.SendConfirmationAsync(message, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "{Event}: {UserId}", AuthAuditEvents.ResendMailFailed, userId);
            return new ResendResult.MailFailed();
        }

        await unitOfWork.SaveChangesAsync(ct);

        logger.LogInformation(
            "{Event}: {Method} to {UserId}",
            AuthAuditEvents.ConfirmationSent, method.ToColumn(), userId);
        logger.LogInformation("{Event}: {UserId}", AuthAuditEvents.ResendSucceeded, userId);

        return new ResendResult.Accepted(
            message.Ticket(issued.AttemptId, issuance.ExpiresAt, resendAfter));
    }
}

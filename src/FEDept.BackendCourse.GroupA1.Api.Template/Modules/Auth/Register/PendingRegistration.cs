using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;
using Microsoft.Extensions.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;

public sealed class PendingRegistration(
    IChallengeRepository challenges,
    IEmailSender emailSender,
    IUnitOfWork unitOfWork,
    IOptions<CodeOptions> codeOptions,
    IOptions<ResendOptions> resendOptions,
    IOptions<RegistrationOptions> registrationOptions,
    ILogger<PendingRegistration> logger)
{
    private readonly CodeOptions _codeOptions = codeOptions.Value;
    private readonly ResendOptions _resendOptions = resendOptions.Value;
    private readonly RegistrationOptions _registrationOptions = registrationOptions.Value;

    public async Task<PendingRegistrationResult> IssueAsync(User user, CancellationToken ct)
    {
        ChallengeMethod method = ConfirmationChallenge.FromConfig(_registrationOptions.Method);

        (ChallengeIssuance issuance, string secret, TimeSpan ttl, TimeSpan resendAfter) =
            ConfirmationChallenge.New(method, _codeOptions, _resendOptions);

        IssuedChallenge issued = await unitOfWork.InTransactionAsync(async token =>
        {
            await unitOfWork.SaveChangesAsync(token);

            IssuedChallenge result = await challenges.IssueAsync(
                user.Id, issuance, TimeSpan.Zero, token);

            await unitOfWork.SaveChangesAsync(token);
            return result;
        }, ct);

        if (issued.Outcome == CodeIssue.Throttled)
        {
            logger.LogWarning("{Event}", AuthAuditEvents.RegisterEmailTaken);
            throw new EmailAlreadyTakenException();
        }

        var message = new ConfirmationMessage(user.Email, method, secret, ttl);

        try
        {
            await emailSender.SendConfirmationAsync(message, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "{Event}: {UserId}", AuthAuditEvents.RegisterMailFailed, user.Id);
            return new PendingRegistrationResult.MailFailed();
        }

        logger.LogInformation(
            "{Event}: {Method} to {UserId}",
            AuthAuditEvents.ConfirmationSent, method.ToColumn(), user.Id);

        return new PendingRegistrationResult.Issued(
            message.Ticket(issued.AttemptId, issuance.ExpiresAt, resendAfter));
    }
}

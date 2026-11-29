using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;
using Microsoft.Extensions.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;

public sealed class PendingRegistration(
    IChallengeRepository challenges,
    IUserRegistrationRepository users,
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

        (ConfirmationMessage message, byte[] hash) = ConfirmationChallenge.New(
            user.Email, user.Id, method, _codeOptions, _resendOptions);

        CodeIssue issued = await unitOfWork.InTransactionAsync(async token =>
        {
            await unitOfWork.SaveChangesAsync(token);

            CodeIssue result = await challenges.IssueAsync(
                user.Id, method, hash, message.ExpiresAt, TimeSpan.Zero, token);

            await unitOfWork.SaveChangesAsync(token);
            return result;
        }, ct);

        if (issued == CodeIssue.Throttled)
        {
            logger.LogWarning("{Event}", AuthAuditEvents.RegisterEmailTaken);
            throw new EmailAlreadyTakenException();
        }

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

        return new PendingRegistrationResult.Issued(message.Ticket);
    }
}

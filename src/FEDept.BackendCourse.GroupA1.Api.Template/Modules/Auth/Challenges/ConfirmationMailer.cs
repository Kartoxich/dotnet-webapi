using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Challenges;

public sealed class ConfirmationMailer(IEmailSender emailSender, ILogger<ConfirmationMailer> logger)
    : IConfirmationMailer
{
    public async Task<bool> TrySendAsync(Guid userId, ConfirmationMessage message, CancellationToken ct)
    {
        try
        {
            await emailSender.SendConfirmationAsync(message, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(
                ex, "{Event}: {UserId} {Purpose} {AttemptId}",
                AuthAuditEvents.ConfirmationMailFailed, userId, message.Purpose, message.Ticket.AttemptId);
            return false;
        }

        logger.LogInformation(
            "{Event}: {Method} {Purpose} to {UserId} {AttemptId}",
            AuthAuditEvents.ConfirmationSent, message.Method.ToColumn(), message.Purpose, userId, message.Ticket.AttemptId);
        return true;
    }
}

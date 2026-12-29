using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Challenges;

public sealed class ConfirmationMailer(IEmailSender emailSender, IAuthAudit audit)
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
            audit.Write(
                LogLevel.Error, AuthAuditEvents.ConfirmationMailFailed,
                new AuditFields(
                    UserId: userId, Method: message.Method.ToColumn(), AttemptId: message.Ticket.AttemptId,
                    Reason: message.Purpose.ToString()),
                new InvalidOperationException($"SMTP send failed: {ex.GetType().Name}"));
            return false;
        }

        audit.Write(
            LogLevel.Information, AuthAuditEvents.ConfirmationSent,
            new AuditFields(
                UserId: userId, Method: message.Method.ToColumn(), AttemptId: message.Ticket.AttemptId,
                Reason: message.Purpose.ToString()));
        return true;
    }
}

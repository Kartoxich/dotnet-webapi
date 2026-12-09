namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

public interface IConfirmationMailer
{
    Task<bool> TrySendAsync(Guid userId, ConfirmationMessage message, CancellationToken ct);
}

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

public interface IConfirmationStrategy
{
    Task<ConfirmResult> ConfirmAsync(ConfirmRequest request, CancellationToken ct);
}

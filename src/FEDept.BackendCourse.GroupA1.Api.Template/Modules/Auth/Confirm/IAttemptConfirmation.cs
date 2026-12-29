using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

public interface IAttemptConfirmation
{
    Task<ConfirmResult> ConfirmAsync(AttemptInfo attempt, ChallengeMethod method, CancellationToken ct);
}

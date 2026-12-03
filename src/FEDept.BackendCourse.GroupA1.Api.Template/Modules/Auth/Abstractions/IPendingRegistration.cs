using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Challenges;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

public interface IPendingRegistration
{
    Task<ChallengeDeliveryResult> IssueAsync(User user, CancellationToken ct);
}

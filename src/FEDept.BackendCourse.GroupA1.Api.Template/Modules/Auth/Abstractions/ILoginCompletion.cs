using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

public interface ILoginCompletion
{
    Task<LoginResult> CompleteAsync(Guid userId, CancellationToken ct);
}

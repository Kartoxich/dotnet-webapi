namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

public interface IUserStatusRepository
{
    Task<UserStatus?> FindStatusByIdAsync(Guid userId, CancellationToken ct);
}

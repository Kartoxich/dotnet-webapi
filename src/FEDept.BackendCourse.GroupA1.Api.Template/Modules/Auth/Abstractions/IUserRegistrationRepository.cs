using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

public interface IUserRegistrationRepository
{
    Task<Guid> AddAsync(User user, CancellationToken ct);
    Task<Guid?> FindIdByEmailAsync(string email, CancellationToken ct);
}

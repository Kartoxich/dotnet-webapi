using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

public interface IUserRegistrationRepository
{
    void Add(User user);
    Task<Guid?> FindIdByEmailAsync(string email, CancellationToken ct);
    Task<Guid?> FindPendingIdByEmailAsync(string email, CancellationToken ct);
    Task<ConfirmedUser?> TryMarkActiveAsync(Guid id, DateTimeOffset now, CancellationToken ct);
}

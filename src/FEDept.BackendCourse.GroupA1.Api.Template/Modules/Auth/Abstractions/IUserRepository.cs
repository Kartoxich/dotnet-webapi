namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

public interface IUserRepository
{
    Task<Guid> CreateAsync(string email, string passwordHash, UserStatus status, CancellationToken ct);
    Task<Guid?> FindIdByEmailAsync(string email, CancellationToken ct);
    Task<ConfirmedUser?> TryMarkActiveAsync(Guid id, CancellationToken ct);
    Task<Guid?> FindPendingIdByEmailAsync(string email, CancellationToken ct);
}

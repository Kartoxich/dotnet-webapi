namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

public interface IUserLookupRepository
{
    Task<Guid?> FindPendingIdByEmailAsync(string email, CancellationToken ct);
}

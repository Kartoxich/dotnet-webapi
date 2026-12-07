namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

public interface IUserCredentialsRepository
{
    Task<LoginUser?> FindByEmailAsync(string email, CancellationToken ct = default);
}

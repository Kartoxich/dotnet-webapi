namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

public interface IUserActivationRepository
{
    Task<ConfirmedUser?> TryMarkActiveAsync(Guid id, DateTimeOffset now, CancellationToken ct);
}

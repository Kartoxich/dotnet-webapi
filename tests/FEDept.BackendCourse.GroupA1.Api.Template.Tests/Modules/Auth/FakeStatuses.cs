using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth;

internal sealed class FakeStatuses : IUserStatusRepository
{
    private readonly UserStatus? _status;
    private readonly Exception? _failure;

    public FakeStatuses(UserStatus? status) => _status = status;

    public FakeStatuses(Exception failure) => _failure = failure;

    public int Calls { get; private set; }
    public Guid? LastId { get; private set; }

    public Task<UserStatus?> FindStatusByIdAsync(Guid userId, CancellationToken ct)
    {
        Calls++;
        LastId = userId;
        return _failure is null ? Task.FromResult(_status) : Task.FromException<UserStatus?>(_failure);
    }
}

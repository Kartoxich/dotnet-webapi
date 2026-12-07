using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;

public sealed class DummyPasswordHash(IPasswordHasher hasher)
{
    public string Value { get; } = hasher.Hash(Guid.NewGuid().ToString("N"));
}

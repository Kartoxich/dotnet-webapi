namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

public sealed record LockedUser(Guid Id, string Email, UserStatus Status);

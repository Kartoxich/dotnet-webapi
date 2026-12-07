namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

public sealed record LoginUser(Guid Id, string PasswordHash, UserStatus Status);

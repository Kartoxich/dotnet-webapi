namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login.Confirm;

public sealed record LoginConfirmRequest(Guid? AttemptId, string? Code, string? Token);

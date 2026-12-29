namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

public sealed record IssuedChallenge(CodeIssue Outcome, Guid AttemptId, TimeSpan? Wait = null);

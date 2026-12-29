namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

public sealed record ConfirmationMailFailedResponse(
    bool ConfirmationRequired,
    string Method,
    Guid AttemptId,
    int RetryAfterSeconds);

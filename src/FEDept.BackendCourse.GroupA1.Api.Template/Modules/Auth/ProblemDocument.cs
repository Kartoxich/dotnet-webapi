namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;

public sealed record ProblemDocument(
    string? Type,
    string? Title,
    int? Status,
    string? Detail,
    string? Instance,
    string? Code = null);

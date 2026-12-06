namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

public interface IJwtService
{
    string IssueAccess(Guid userId);
    string IssueRefresh(Guid userId);
    JwtCheckResult ValidateAccess(string? token);
    JwtCheckResult ValidateRefresh(string? token);
}

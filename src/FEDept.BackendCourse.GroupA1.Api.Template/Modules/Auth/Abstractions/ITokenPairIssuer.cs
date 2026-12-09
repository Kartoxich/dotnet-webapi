namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

public interface ITokenPairIssuer
{
    TokenIssueResult Issue(Guid userId);
}

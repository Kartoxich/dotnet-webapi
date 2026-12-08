namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

public interface ITokenPairIssuer
{
    TokenPair Issue(Guid userId);
}

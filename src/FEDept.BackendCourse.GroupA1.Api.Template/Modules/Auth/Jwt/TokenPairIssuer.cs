using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Jwt;

public sealed class TokenPairIssuer(IJwtService jwt) : ITokenPairIssuer
{
    public TokenIssueResult Issue(Guid userId)
    {
        try
        {
            return new TokenIssueResult.Issued(new TokenPair(jwt.IssueAccess(userId), jwt.IssueRefresh(userId)));
        }
        catch (Exception e)
        {
            return new TokenIssueResult.Failed(e);
        }
    }
}

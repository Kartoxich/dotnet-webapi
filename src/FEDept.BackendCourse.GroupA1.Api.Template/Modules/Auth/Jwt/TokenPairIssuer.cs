using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Jwt;

public sealed class TokenPairIssuer(IJwtService jwt) : ITokenPairIssuer
{
    public TokenPair Issue(Guid userId) => new(jwt.IssueAccess(userId), jwt.IssueRefresh(userId));
}

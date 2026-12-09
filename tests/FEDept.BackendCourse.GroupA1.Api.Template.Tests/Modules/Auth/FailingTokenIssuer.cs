using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth;

internal sealed class FailingTokenIssuer : ITokenPairIssuer
{
    public TokenIssueResult Issue(Guid userId) =>
        new TokenIssueResult.Failed(new InvalidOperationException("signing"));
}

using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

public interface IChallengeIssuer
{
    Task<IssuedChallenge> IssueAsync(
        Guid userId, ChallengeIssuance challenge, TimeSpan cooldown, CancellationToken ct);
}

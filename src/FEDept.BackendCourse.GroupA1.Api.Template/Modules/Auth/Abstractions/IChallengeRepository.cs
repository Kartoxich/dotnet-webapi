using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

public interface IChallengeRepository
{
    Task<IssuedChallenge> IssueAsync(Guid userId, ChallengeIssuance challenge, TimeSpan cooldown, CancellationToken ct);

    Task AddAsync(Guid userId, ChallengeIssuance challenge, CancellationToken ct);

    Task<AttemptInfo?> FindLiveAsync(Guid attemptId, CancellationToken ct);

    Task<AttemptInfo?> FindLiveBySecretHashAsync(byte[] secretHash, CancellationToken ct);

    Task<bool> RegisterWrongAttemptAsync(Guid attemptId, int maxAttempts, CancellationToken ct);

    Task<bool> TryMarkConsumedAsync(Guid attemptId, CancellationToken ct);
}

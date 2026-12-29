namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

public interface IChallengeAttempts
{
    /// Also returns an attempt used up by wrong codes, so the caller can answer "exhausted".
    Task<AttemptInfo?> FindForCodeAsync(Guid attemptId, int maxAttempts, CancellationToken ct);

    Task<AttemptInfo?> FindLiveBySecretHashAsync(byte[] secretHash, CancellationToken ct);

    Task<bool> RegisterWrongAttemptAsync(Guid attemptId, byte[] secretHash, int maxAttempts, CancellationToken ct);

    Task<bool> TryMarkConsumedAsync(Guid attemptId, byte[] secretHash, CancellationToken ct);
}

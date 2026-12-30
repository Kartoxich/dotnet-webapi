using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

public sealed record LockedRegistration(LockedUser User, RegistrationChallenge? Latest);

public sealed record LockedRegistrationAttempt(LockedUser User, RegistrationChallenge Attempt);

public interface IRegistrationChallenges
{
    Task<LockedRegistration?> LockForUserAsync(Guid userId, CancellationToken ct);

    Task<LockedRegistrationAttempt?> LockAttemptAsync(Guid attemptId, CancellationToken ct);

    Task<LockedRegistrationAttempt?> LockMagicLinkAsync(byte[] secretHash, CancellationToken ct);

    void Add(RegistrationChallenge challenge);
}

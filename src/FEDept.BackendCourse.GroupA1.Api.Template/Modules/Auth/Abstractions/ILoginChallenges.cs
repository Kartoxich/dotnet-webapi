using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

public sealed record LockedUser(Guid Id, string Email, UserStatus Status);

public sealed record LockedLogin(LockedUser User, LoginChallenge? Live);

public sealed record LockedAttempt(LockedUser User, LoginChallenge Attempt);

public interface ILoginChallenges
{
    Task<LiveLoginAttempt?> FindPausingAsync(Guid userId, CancellationToken ct);

    Task<LockedLogin?> LockForLoginAsync(Guid userId, CancellationToken ct);

    Task<LockedAttempt?> LockAttemptAsync(Guid attemptId, CancellationToken ct);

    void Add(LoginChallenge challenge);
}

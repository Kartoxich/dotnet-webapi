using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth;

using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

internal sealed class FakeUsers
    : IUserRegistrationRepository
{
    public Guid? IdByEmail { get; init; }
    public bool Pending { get; init; } = true;
    public Guid CreatedId { get; } = Guid.NewGuid();
    public Guid AddedId { get; private set; }
    public string? CreatedEmail { get; private set; }
    public string? CreatedHash { get; private set; }
    public UserStatus? CreatedStatus { get; private set; }
    public bool AddCalled { get; private set; }
    public bool FindCalled { get; private set; }
    public Guid? ActivatedId { get; private set; }
    public DateTimeOffset? ActivatedAt { get; private set; }
    public bool ActivationResult { get; init; } = true;

    public void Add(User user)
    {
        AddCalled = true;
        AddedId = user.Id;
        CreatedEmail = user.Email;
        CreatedHash = user.PasswordHash;
        CreatedStatus = user.Status;
    }
    public Task<Guid?> FindIdByEmailAsync(string e, CancellationToken ct)
    { FindCalled = true; return Task.FromResult(IdByEmail); }
    public Task<Guid?> FindPendingIdByEmailAsync(string e, CancellationToken ct)
    { FindCalled = true; return Task.FromResult(Pending ? IdByEmail : null); }
    public Task<ConfirmedUser?> TryMarkActiveAsync(Guid id, DateTimeOffset now, CancellationToken ct)
    {
        ActivatedId = id;
        ActivatedAt = now;
        return Task.FromResult(ActivationResult
            ? new ConfirmedUser(id, $"{id:N}@example.com")
            : null);
    }
}

internal sealed class FakePasswordHasher : IPasswordHasher
{
    public int VerifyCalls { get; private set; }

    public string Hash(string password) => $"hashed:{password}";

    public bool Verify(string password, string hash)
    {
        VerifyCalls++;
        return hash == Hash(password);
    }
}

/// A clock that stands still, so pauses can be asserted to the second.
internal sealed class FixedTime : TimeProvider
{
    public static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    public override DateTimeOffset GetUtcNow() => Now;
}

internal sealed class FakeChallenges : IRegistrationChallenges
{
    public RegistrationChallenge? Attempt { get; init; }
    public CodeIssue IssueResult { get; init; } = CodeIssue.Issued;
    public DateTimeOffset LatestSentAt { get; init; } = FixedTime.Now;
    public int IssueCalls { get; private set; }
    public Guid? LastAttemptId { get; private set; }
    public byte[]? LastSecretHash { get; private set; }
    public Guid? LastUserId { get; private set; }
    public RegistrationChallenge? Added { get; private set; }
    public ChallengeMethod? LastMethod => Added?.Method;
    public Guid? LastIssuedId => Added?.Id;

    public Task<LockedRegistration?> LockForUserAsync(Guid userId, CancellationToken ct)
    {
        IssueCalls++;
        LastUserId = userId;

        RegistrationChallenge? latest = IssueResult == CodeIssue.Throttled
            ? RegistrationChallenge.Start(userId, new ChallengeIssuance(
                Guid.NewGuid(), ChallengeMethod.Otp, [1], LatestSentAt.AddMinutes(10), LatestSentAt))
            : null;

        return Task.FromResult(IssueResult == CodeIssue.NotPending
            ? null
            : new LockedRegistration(Owner(userId), latest));
    }

    public Task<LockedRegistrationAttempt?> LockAttemptAsync(Guid attemptId, CancellationToken ct)
    {
        LastAttemptId = attemptId;
        return Task.FromResult(Attempt is null
            ? null
            : new LockedRegistrationAttempt(Owner(Attempt.UserId), Attempt));
    }

    public Task<LockedRegistrationAttempt?> LockMagicLinkAsync(byte[] secretHash, CancellationToken ct)
    {
        LastSecretHash = secretHash;
        return Task.FromResult(Attempt is { Method: ChallengeMethod.MagicLink }
                               && secretHash.AsSpan().SequenceEqual(Attempt.SecretHash)
            ? new LockedRegistrationAttempt(Owner(Attempt.UserId), Attempt)
            : null);
    }

    public void Add(RegistrationChallenge challenge) => Added = challenge;

    private static LockedUser Owner(Guid id) => new(id, $"{id:N}@example.com", UserStatus.Pending);
}

internal sealed class FakeUnitOfWork : IUnitOfWork
{
    public int SaveCount { get; private set; }
    public int TransactionCount { get; private set; }
    public int CommittedCount { get; private set; }
    public Exception? SaveFailure { get; set; }

    public Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        SaveCount++;

        if (SaveFailure is { } failure)
        {
            throw failure;
        }

        return Task.FromResult(1);
    }

    public async Task<T> InTransactionAsync<T>(
        Func<CancellationToken, Task<T>> work, CancellationToken ct)
    {
        TransactionCount++;
        T result = await work(ct);
        CommittedCount++;
        return result;
    }
}

internal sealed class FakeEmailSender : IEmailSender
{
    public List<ConfirmationMessage> Sent { get; } = new();
    public Task SendConfirmationAsync(ConfirmationMessage message, CancellationToken ct)
    { Sent.Add(message); return Task.CompletedTask; }
}

internal sealed class BrokenEmailSender : IEmailSender
{
    public Task SendConfirmationAsync(ConfirmationMessage message, CancellationToken ct)
        => throw new InvalidOperationException("mailpit is down");
}

internal sealed class NoopEmailSender : IEmailSender
{
    public Task SendConfirmationAsync(ConfirmationMessage message, CancellationToken ct)
        => Task.CompletedTask;
}

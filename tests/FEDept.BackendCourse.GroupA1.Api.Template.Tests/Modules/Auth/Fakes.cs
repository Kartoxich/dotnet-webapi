using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth;

using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

internal sealed class FakeUsers
    : IUserRegistrationRepository, IUserActivationRepository, IUserLookupRepository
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

    public Task<Guid> AddAsync(User user, CancellationToken ct)
    {
        AddCalled = true;
        AddedId = user.Id;
        CreatedEmail = user.Email;
        CreatedHash = user.PasswordHash;
        CreatedStatus = user.Status;
        return Task.FromResult(user.Id);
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
    public string Hash(string password) => $"hashed:{password}";
}

internal sealed class FakeChallenges : IChallengeRepository
{
    public AttemptInfo? Attempt { get; init; }
    public CodeIssue IssueResult { get; init; } = CodeIssue.Issued;
    public bool ConsumeResult { get; init; } = true;
    public bool ChargeResult { get; init; } = true;
    public bool MarkConsumedCalled { get; private set; }
    public int IssueCalls { get; private set; }
    public int AddCalls { get; private set; }
    public int WrongAttemptCalls { get; private set; }
    public int? LastMaxAttempts { get; private set; }
    public TimeSpan? LastCooldown { get; private set; }
    public Guid? LastAttemptId { get; private set; }
    public ChallengeMethod? LastMethod { get; private set; }
    public byte[]? LastSecretHash { get; private set; }
    public Guid? LastIssuedId { get; private set; }
    public Guid? LastUserId { get; private set; }

    public byte[]? SecretHash { get; init; }

    public Task<IssuedChallenge> IssueAsync(
        Guid u, ChallengeIssuance challenge, TimeSpan c, CancellationToken ct)
    {
        IssueCalls++;
        LastUserId = u;
        LastCooldown = c;
        LastMethod = challenge.Method;
        LastSecretHash = challenge.SecretHash;
        LastIssuedId = challenge.Id;
        return Task.FromResult(new IssuedChallenge(IssueResult, challenge.Id));
    }

    public Task AddAsync(Guid u, ChallengeIssuance challenge, CancellationToken ct)
    {
        AddCalls++;
        LastMethod = challenge.Method;
        LastSecretHash = challenge.SecretHash;
        LastIssuedId = challenge.Id;
        return Task.CompletedTask;
    }

    public Task<AttemptInfo?> FindLiveBySecretHashAsync(byte[] hash, CancellationToken ct)
    {
        LastSecretHash = hash;
        return Task.FromResult(SecretHash is null || hash.AsSpan().SequenceEqual(SecretHash)
            ? Attempt
            : null);
    }

    public Task<AttemptInfo?> FindLiveAsync(Guid attemptId, CancellationToken ct)
    { LastAttemptId = attemptId; return Task.FromResult(Attempt); }

    public Task<bool> RegisterWrongAttemptAsync(Guid attemptId, int maxAttempts, CancellationToken ct)
    {
        WrongAttemptCalls++;
        LastMaxAttempts = maxAttempts;
        LastAttemptId = attemptId;
        return Task.FromResult(ChargeResult);
    }

    public Task<bool> TryMarkConsumedAsync(Guid attemptId, CancellationToken ct)
    { MarkConsumedCalled = true; LastAttemptId = attemptId; return Task.FromResult(ConsumeResult); }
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

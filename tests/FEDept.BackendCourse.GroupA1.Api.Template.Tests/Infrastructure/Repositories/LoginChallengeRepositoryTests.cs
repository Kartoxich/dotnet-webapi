using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Persistence;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Infrastructure.Repositories;

/// <summary>Real Postgres: the row locks cannot be checked with fakes.</summary>
public class LoginChallengeRepositoryTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    // ---- FindLiveSentAtAsync -------------------------------------------------------------

    [Fact]
    public async Task FindLiveSentAt_NoAttempt_ReturnsNull()
    {
        (User user, _) = await SeedAsync(attempt: false);

        Assert.Null(await InScopeAsync(r => r.FindLiveSentAtAsync(user.Id, default)));
    }

    [Fact]
    public async Task FindLiveSentAt_LiveAttempt_ReturnsItsLastSentAt()
    {
        (User user, LoginChallenge c) = await SeedAsync();

        DateTimeOffset? sent = await InScopeAsync(r => r.FindLiveSentAtAsync(user.Id, default));

        Assert.NotNull(sent);
        Assert.Equal(c.LastSentAt.ToUnixTimeMilliseconds(), sent.Value.ToUnixTimeMilliseconds());
    }

    [Fact]
    public async Task FindLiveSentAt_ConsumedAttempt_ReturnsNull()
    {
        (User user, LoginChallenge c) = await SeedAsync();
        await UpdateAsync(c.Id, a => a.Consume(LoginChallengeConsumedReason.Confirmed, DateTimeOffset.UtcNow));

        Assert.Null(await InScopeAsync(r => r.FindLiveSentAtAsync(user.Id, default)));
    }

    // ---- LockForLoginAsync ---------------------------------------------------------------

    [Fact]
    public async Task LockForLogin_UnknownUser_ReturnsNull()
        => Assert.Null(await InTxAsync(r => r.LockForLoginAsync(Guid.NewGuid(), default)));

    [Fact]
    public async Task LockForLogin_UserWithoutAttempt_ReturnsUserAndNoLive()
    {
        (User user, _) = await SeedAsync(attempt: false);

        LockedLogin? locked = await InTxAsync(r => r.LockForLoginAsync(user.Id, default));

        Assert.NotNull(locked);
        Assert.Equal(user.Email, locked.User.Email);
        Assert.Equal(UserStatus.Active, locked.User.Status);
        Assert.Null(locked.Live);
    }

    [Fact]
    public async Task LockForLogin_PendingUser_ReportsPending()
    {
        (User user, _) = await SeedAsync(attempt: false, requireConfirmation: true);

        LockedLogin? locked = await InTxAsync(r => r.LockForLoginAsync(user.Id, default));

        Assert.Equal(UserStatus.Pending, locked!.User.Status);
    }

    [Fact]
    public async Task LockForLogin_ReturnsOnlyTheLiveAttempt()
    {
        (User user, LoginChallenge old) = await SeedAsync();
        await UpdateAsync(old.Id, a => a.Consume(LoginChallengeConsumedReason.Replaced, DateTimeOffset.UtcNow));
        LoginChallenge current = await AddAttemptAsync(user.Id);

        LockedLogin? locked = await InTxAsync(r => r.LockForLoginAsync(user.Id, default));

        Assert.Equal(current.Id, locked!.Live!.Id);
    }

    // ---- LockAttemptAsync ----------------------------------------------------------------

    [Fact]
    public async Task LockAttempt_UnknownAttempt_ReturnsNull()
        => Assert.Null(await InTxAsync(r => r.LockAttemptAsync(Guid.NewGuid(), default)));

    [Fact]
    public async Task LockAttempt_ReturnsUserAndFreshAttemptState()
    {
        (User user, LoginChallenge c) = await SeedAsync(method: ChallengeMethod.MagicLink);

        LockedAttempt? locked = await InTxAsync(r => r.LockAttemptAsync(c.Id, default));

        Assert.NotNull(locked);
        Assert.Equal(user.Id, locked.User.Id);
        Assert.Equal(user.Email, locked.User.Email);
        Assert.Equal(c.Id, locked.Attempt.Id);
        Assert.Equal(ChallengeMethod.MagicLink, locked.Attempt.Method);
        Assert.Equal(c.SecretHash, locked.Attempt.SecretHash);
        Assert.True(locked.Attempt.IsLive);
    }

    [Fact]
    public async Task LockAttempt_ConsumedAttempt_IsStillReturnedSoTheCallerCanDecide()
    {
        (_, LoginChallenge c) = await SeedAsync();
        await UpdateAsync(c.Id, a => a.Consume(LoginChallengeConsumedReason.UserInactive, DateTimeOffset.UtcNow));

        LockedAttempt? locked = await InTxAsync(r => r.LockAttemptAsync(c.Id, default));

        Assert.Equal(LoginChallengeConsumedReason.UserInactive, locked!.Attempt.ConsumedReason);
    }

    // ---- the locks really lock -----------------------------------------------------------

    [Fact]
    public async Task LockAttempt_SecondTransactionWaitsUntilTheFirstEnds()
    {
        (_, LoginChallenge c) = await SeedAsync();
        var firstHoldsLock = new TaskCompletionSource();
        var releaseFirst = new TaskCompletionSource();

        Task first = InTxAsync(async r =>
        {
            await r.LockAttemptAsync(c.Id, default);
            firstHoldsLock.SetResult();
            await releaseFirst.Task;
            return 0;
        });
        await firstHoldsLock.Task.WaitAsync(Wait);

        Task<LockedAttempt?> second = InTxAsync(r => r.LockAttemptAsync(c.Id, default));

        await Task.Delay(700); // long enough for an unlocked query to have finished
        Assert.False(second.IsCompleted, "second transaction got the row while the first still held the lock");

        releaseFirst.SetResult();
        await first.WaitAsync(Wait);
        Assert.NotNull(await second.WaitAsync(Wait));
    }

    [Fact]
    public async Task LockForLogin_BlocksAnotherLockOfTheSameUserEvenThroughAnotherAttempt()
    {
        // user is locked first, so a login and a confirm for the same user are serialised.
        (User user, LoginChallenge c) = await SeedAsync();
        var firstHoldsLock = new TaskCompletionSource();
        var releaseFirst = new TaskCompletionSource();

        Task first = InTxAsync(async r =>
        {
            await r.LockForLoginAsync(user.Id, default);
            firstHoldsLock.SetResult();
            await releaseFirst.Task;
            return 0;
        });
        await firstHoldsLock.Task.WaitAsync(Wait);

        Task<LockedAttempt?> second = InTxAsync(r => r.LockAttemptAsync(c.Id, default));

        await Task.Delay(700);
        Assert.False(second.IsCompleted);

        releaseFirst.SetResult();
        await first.WaitAsync(Wait);
        await second.WaitAsync(Wait);
    }

    [Fact]
    public async Task ParallelWrongEntries_NeverCountMoreThanTheLimit()
    {
        const int max = 5;
        (_, LoginChallenge c) = await SeedAsync();

        // 12 requests at once, each a wrong OTP. Without row locks they would read the same counter.
        await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => WrongEntryAsync(c.Id, max)));

        LoginChallenge final = await LoadAsync(c.Id);
        Assert.Equal(max, final.Attempts);
        Assert.Equal(LoginChallengeConsumedReason.AttemptsExhausted, final.ConsumedReason);
    }

    // ---- Add + unique live index ---------------------------------------------------------

    [Fact]
    public async Task ConsumeOldThenAddNew_InTwoSaves_Works()
    {
        (User user, LoginChallenge old) = await SeedAsync();
        var fresh = LoginChallenge.Start(
            user.Id,
            new ChallengeIssuance(Guid.CreateVersion7(), ChallengeMethod.Otp, [5], DateTimeOffset.UtcNow, DateTimeOffset.UtcNow));

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<ILoginChallenges>();
            var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            await uow.InTransactionAsync(async ct =>
            {
                LockedLogin locked = (await repo.LockForLoginAsync(user.Id, ct))!;
                locked.Live!.Consume(LoginChallengeConsumedReason.Replaced, DateTimeOffset.UtcNow);
                await uow.SaveChangesAsync(ct);
                repo.Add(fresh);
                await uow.SaveChangesAsync(ct);
                return 0;
            }, default);
        }

        Assert.Equal(LoginChallengeConsumedReason.Replaced, (await LoadAsync(old.Id)).ConsumedReason);
        Assert.True((await LoadAsync(fresh.Id)).IsLive);
    }

    [Fact]
    public async Task Add_SecondLiveAttemptForTheSameUser_IsRejectedByTheDatabase()
    {
        (User user, _) = await SeedAsync();

        await Assert.ThrowsAsync<DbUpdateException>(() => AddAttemptAsync(user.Id));
    }

    // ---- helpers -------------------------------------------------------------------------

    private async Task WrongEntryAsync(Guid attemptId, int max)
    {
        await InTxScopedAsync(async (repo, uow) =>
        {
            LockedAttempt? locked = await repo.LockAttemptAsync(attemptId, default);
            if (locked is { Attempt.IsLive: true })
            {
                locked.Attempt.RegisterWrongEntry(max, DateTimeOffset.UtcNow);
                await uow.SaveChangesAsync();
            }
            return 0;
        });
    }

    private async Task<(User User, LoginChallenge Challenge)> SeedAsync(
        bool attempt = true, bool requireConfirmation = false, ChallengeMethod method = ChallengeMethod.Otp)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        User user = User.Register($"lock-{Guid.NewGuid():N}@example.com", "hash", requireConfirmation);
        db.Users.Add(user);
        await db.SaveChangesAsync();

        LoginChallenge? challenge = null;
        if (attempt)
        {
            challenge = NewAttempt(user.Id, method);
            db.LoginChallenges.Add(challenge);
            await db.SaveChangesAsync();
        }
        return (user, challenge!);
    }

    private static LoginChallenge NewAttempt(Guid userId, ChallengeMethod method = ChallengeMethod.Otp)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        return LoginChallenge.Start(
            userId, new ChallengeIssuance(Guid.CreateVersion7(), method, [1, 2, 3, 4], now.AddMinutes(10), now));
    }

    private async Task<LoginChallenge> AddAttemptAsync(Guid userId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        LoginChallenge c = NewAttempt(userId);
        db.LoginChallenges.Add(c);
        await db.SaveChangesAsync();
        return c;
    }

    private async Task UpdateAsync(Guid id, Action<LoginChallenge> change)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        LoginChallenge c = await db.LoginChallenges.SingleAsync(x => x.Id == id);
        change(c);
        await db.SaveChangesAsync();
    }

    private async Task<LoginChallenge> LoadAsync(Guid id)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.LoginChallenges.AsNoTracking().SingleAsync(x => x.Id == id);
    }

    private async Task<T> InScopeAsync<T>(Func<ILoginChallenges, Task<T>> action)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<ILoginChallenges>());
    }

    private Task<T> InTxAsync<T>(Func<ILoginChallenges, Task<T>> action) =>
        InTxScopedAsync((repo, _) => action(repo));

    private async Task<T> InTxScopedAsync<T>(Func<ILoginChallenges, IUnitOfWork, Task<T>> action)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var repo = scope.ServiceProvider.GetRequiredService<ILoginChallenges>();
        var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        return await uow.InTransactionAsync(_ => action(repo, uow), default);
    }
}

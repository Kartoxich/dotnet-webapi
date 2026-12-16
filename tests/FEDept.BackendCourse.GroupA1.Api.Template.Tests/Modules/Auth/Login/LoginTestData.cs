using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Persistence;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Login;

/// <summary>Real-Postgres seeding and inspection shared by the login confirm and resend tests.</summary>
internal sealed class LoginTestData(IServiceProvider services, TimeProvider time)
{
    public const string Key = "login-key-login-key-login-key-login-key-123";
    public static readonly TimeSpan Ttl = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan Cooldown = TimeSpan.FromSeconds(60);
    public const int MaxAttempts = 5;

    public static IOptions<LoginOptions> LoginOptionsFor(string method = "otp") => Options.Create(new LoginOptions
    {
        ChallengeHmacKey = Key,
        EmailConfirmationEnabled = true,
        EmailConfirmationMethod = method,
        FailureLimit = 5,
        FailureWindowMinutes = 15,
        PerMinute = 10,
    });

    public static IOptions<CodeOptions> CodeOptionsFor() => Options.Create(new CodeOptions
    {
        MaxAttempts = MaxAttempts, PerMinute = 10, TtlMinutes = (int)Ttl.TotalMinutes, Key = Key + "x",
    });

    public static IOptions<ResendOptions> ResendOptionsFor() => Options.Create(new ResendOptions
    {
        CooldownSeconds = (int)Cooldown.TotalSeconds, PerMinute = 10,
    });

    public async Task<User> SeedUserAsync(bool pending = false)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        User user = User.Register($"lc-{Guid.NewGuid():N}@example.com", "hash", requireConfirmation: pending);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    /// <summary>Inserts a live attempt the way login does, and returns its id and the plain secret.</summary>
    public async Task<(Guid Id, string Secret)> SeedAttemptAsync(Guid userId, ChallengeMethod method = ChallengeMethod.Otp)
    {
        (ChallengeIssuance issuance, string secret) = ConfirmationChallenge.New(method, System.Text.Encoding.UTF8.GetBytes(Key), Ttl, time);

        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.LoginChallenges.Add(LoginChallenge.Start(userId, issuance));
        await db.SaveChangesAsync();

        return (issuance.Id, secret);
    }

    public async Task<LoginChallenge> AttemptAsync(Guid attemptId)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.LoginChallenges.AsNoTracking().SingleAsync(c => c.Id == attemptId);
    }

    public async Task ConsumeAsync(Guid attemptId, LoginChallengeConsumedReason reason)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        LoginChallenge attempt = await db.LoginChallenges.SingleAsync(c => c.Id == attemptId);
        attempt.Consume(reason, time.GetUtcNow());
        await db.SaveChangesAsync();
    }

    public async Task WrongEntriesAsync(Guid attemptId, int count)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        LoginChallenge attempt = await db.LoginChallenges.SingleAsync(c => c.Id == attemptId);
        for (int i = 0; i < count; i++)
        {
            attempt.RegisterWrongEntry(MaxAttempts, time.GetUtcNow());
        }

        await db.SaveChangesAsync();
    }

    public async Task SetStatusAsync(Guid userId, UserStatus status)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        User user = await db.Users.SingleAsync(u => u.Id == userId);
        user.Status = status;
        await db.SaveChangesAsync();
    }

    public static string WrongCode(string code) => code == "000000" ? "111111" : "000000";
}

internal sealed class ThrowingUnitOfWork : IUnitOfWork
{
    public Task<int> SaveChangesAsync(CancellationToken ct = default) => throw new InvalidOperationException("db down");

    public Task<T> InTransactionAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct) =>
        throw new InvalidOperationException("db down");
}

internal sealed class ListLogger<T> : ILogger<T>
{
    private readonly List<string> _lines = [];

    public IReadOnlyList<string> Lines
    {
        get { lock (_lines) { return [.. _lines]; } }
    }

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        lock (_lines)
        {
            _lines.Add(formatter(state, exception));
            if (exception is not null)
            {
                _lines.Add(exception.ToString());
            }
        }
    }

    public string All => string.Join("\n", Lines);
}

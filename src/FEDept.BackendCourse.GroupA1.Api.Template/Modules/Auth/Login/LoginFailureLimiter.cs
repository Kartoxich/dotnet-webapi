using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;

public sealed class LoginFailureLimiter(
    IMemoryCache cache,
    TimeProvider time,
    IOptions<LoginOptions> options) : ILoginFailureLimiter
{
    private sealed record Entry(int Count, DateTimeOffset ExpiresAt, Guid? UserId = null);

    private readonly Lock _gate = new();

    public TimeSpan? RetryAfter(string normalizedEmail, string clientIp)
    {
        if (!cache.TryGetValue(Key(normalizedEmail, clientIp), out Entry? entry) || entry is null)
        {
            return null;
        }

        TimeSpan remaining = entry.ExpiresAt - time.GetUtcNow();
        return entry.Count >= options.Value.FailureLimit && remaining > TimeSpan.Zero ? remaining : null;
    }

    public TimeSpan? TryReserve(string normalizedEmail, string clientIp)
    {
        var key = Key(normalizedEmail, clientIp);

        lock (_gate)
        {
            if (RetryAfter(normalizedEmail, clientIp) is { } retryAfter)
            {
                return retryAfter;
            }

            DateTimeOffset now = time.GetUtcNow();
            Entry next = cache.TryGetValue(key, out Entry? current) && current is not null && current.ExpiresAt > now
                ? current with { Count = current.Count + 1 }
                : new Entry(1, now.AddMinutes(options.Value.FailureWindowMinutes));

            Store(key, next, now);
            return null;
        }
    }

    public void Release(string normalizedEmail, string clientIp)
    {
        var key = Key(normalizedEmail, clientIp);

        lock (_gate)
        {
            DateTimeOffset now = time.GetUtcNow();
            if (!cache.TryGetValue(key, out Entry? current) || current is null || current.ExpiresAt <= now)
            {
                return;
            }

            if (current.Count <= 1)
            {
                cache.Remove(key);
                return;
            }

            Store(key, current with { Count = current.Count - 1 }, now);
        }
    }

    public void Identify(string normalizedEmail, string clientIp, Guid userId)
    {
        var key = Key(normalizedEmail, clientIp);

        lock (_gate)
        {
            DateTimeOffset now = time.GetUtcNow();
            if (cache.TryGetValue(key, out Entry? current) && current is not null && current.ExpiresAt > now)
            {
                Store(key, current with { UserId = userId }, now);
            }
        }
    }

    public Guid? KnownUser(string normalizedEmail, string clientIp)
    {
        lock (_gate)
        {
            return cache.TryGetValue(Key(normalizedEmail, clientIp), out Entry? entry) ? entry?.UserId : null;
        }
    }

    private void Store(string key, Entry entry, DateTimeOffset now) =>
        cache.Set(key, entry, new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = entry.ExpiresAt - now });

    private static string Key(string normalizedEmail, string clientIp) => $"login-failures:{normalizedEmail}|{clientIp}";
}

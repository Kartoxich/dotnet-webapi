using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Login;

public sealed class LoginFailureLimiterTests : IDisposable
{
    private const string Email = "user@example.com";
    private const string Ip = "10.0.0.1";
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(15);

    private readonly FakeTimeProvider _time = new();
    private readonly MemoryCache _cache = new(new MemoryCacheOptions());
    private readonly LoginFailureLimiter _limiter;

    public LoginFailureLimiterTests() =>
        _limiter = new LoginFailureLimiter(_cache, _time, LoginTestData.LoginOptionsFor());

    public void Dispose() => _cache.Dispose();

    private void Fail(int times, string email = Email, string ip = Ip)
    {
        for (var i = 0; i < times; i++)
        {
            _limiter.RecordFailure(email, ip);
        }
    }

    [Fact]
    public void NoFailures_NotBlocked() => Assert.Null(_limiter.RetryAfter(Email, Ip));

    [Fact]
    public void UnderTheLimit_NotBlocked()
    {
        Fail(4);

        Assert.Null(_limiter.RetryAfter(Email, Ip));
    }

    [Fact]
    public void AtTheLimit_BlockedForTheWholeWindow()
    {
        Fail(5);

        Assert.Equal(Window, _limiter.RetryAfter(Email, Ip));
    }

    [Fact]
    public void RetryAfter_ShrinksAsTimePasses()
    {
        Fail(5);
        _time.Advance(TimeSpan.FromMinutes(10));

        Assert.Equal(TimeSpan.FromMinutes(5), _limiter.RetryAfter(Email, Ip));
    }

    [Fact]
    public void WindowEnd_Unblocks()
    {
        Fail(5);
        _time.Advance(Window);

        Assert.Null(_limiter.RetryAfter(Email, Ip));
    }

    [Fact]
    public void WindowStartsAtFirstFailure_LaterFailuresDoNotExtendIt()
    {
        Fail(1);
        _time.Advance(TimeSpan.FromMinutes(10));
        Fail(4);

        Assert.Equal(TimeSpan.FromMinutes(5), _limiter.RetryAfter(Email, Ip));
    }

    [Fact]
    public void FailuresAfterTheLimit_DoNotExtendTheBlock()
    {
        Fail(5);
        _time.Advance(TimeSpan.FromMinutes(10));
        Fail(3);

        Assert.Equal(TimeSpan.FromMinutes(5), _limiter.RetryAfter(Email, Ip));
    }

    [Fact]
    public void AfterTheWindow_CounterStartsOver()
    {
        Fail(4);
        _time.Advance(Window);
        Fail(4);

        Assert.Null(_limiter.RetryAfter(Email, Ip));
    }

    [Fact]
    public void OtherEmail_IsIndependent()
    {
        Fail(5);

        Assert.Null(_limiter.RetryAfter("other@example.com", Ip));
    }

    [Fact]
    public void OtherIp_IsIndependent()
    {
        Fail(5);

        Assert.Null(_limiter.RetryAfter(Email, "10.0.0.2"));
    }

    [Fact]
    public async Task ParallelFailures_AreAllCounted()
    {
        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Task.Run(() => _limiter.RecordFailure(Email, Ip))));

        Assert.NotNull(_limiter.RetryAfter(Email, Ip));
    }
}

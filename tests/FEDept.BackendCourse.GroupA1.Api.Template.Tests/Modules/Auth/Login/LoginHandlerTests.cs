using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Jwt;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Login;

public sealed class LoginHandlerTests : IDisposable
{
    private const string Email = "user@example.com";
    private const string Password = "correct horse";
    private const string Ip = "10.0.0.1";

    private readonly Guid _userId = Guid.NewGuid();
    private readonly FakePasswordHasher _hasher = new();
    private readonly CapturingAudit _logger = new();
    private readonly FakeTimeProvider _time = new();
    private readonly MemoryCache _cache = new(new MemoryCacheOptions());
    private readonly ILoginFailureLimiter _limiter;

    private readonly JwtService _jwt = TestJwt.Create(new FakeTimeProvider(DateTimeOffset.UtcNow));

    public LoginHandlerTests() =>
        _limiter = new LoginFailureLimiter(_cache, _time, LoginTestData.LoginOptionsFor());

    public void Dispose() => _cache.Dispose();

    private LoginUser UserWith(UserStatus status = UserStatus.Active, string password = Password) =>
        new(_userId, _hasher.Hash(password), status);

    private LoginHandler Create(
        FakeCredentials users, IPasswordHasher? hasher = null, ITokenPairIssuer? tokens = null) =>
        new(users, hasher ?? _hasher,
            new DirectLoginCompletion(tokens ?? new TokenPairIssuer(_jwt), _logger),
            new DummyPasswordHash(_hasher), _limiter, _logger);

    [Fact]
    public async Task ActiveUserWithRightPassword_ReturnsBothTokensForThatUser()
    {
        var result = await Create(new FakeCredentials(UserWith()))
            .LoginAsync(Email, Password, Ip, CancellationToken.None);

        var success = Assert.IsType<LoginResult.Success>(result);
        Assert.Equal(_userId, _jwt.ValidateAccess(success.Tokens.Access).UserId);
        Assert.Equal(_userId, _jwt.ValidateRefresh(success.Tokens.Refresh).UserId);
    }

    [Fact]
    public async Task UnknownEmail_ReturnsInvalidCredentialsAndStillVerifiesOnce()
    {
        var result = await Create(new FakeCredentials(null))
            .LoginAsync(Email, Password, Ip, CancellationToken.None);

        Assert.IsType<LoginResult.InvalidCredentials>(result);
        Assert.Equal(1, _hasher.VerifyCalls);
    }

    [Fact]
    public async Task WrongPassword_ReturnsInvalidCredentials()
    {
        var result = await Create(new FakeCredentials(UserWith()))
            .LoginAsync(Email, "wrong password", Ip, CancellationToken.None);

        Assert.IsType<LoginResult.InvalidCredentials>(result);
        Assert.Equal(1, _hasher.VerifyCalls);
    }

    [Theory]
    [InlineData(UserStatus.Pending)]
    [InlineData(UserStatus.Blocked)]
    [InlineData(UserStatus.Deleting)]
    [InlineData(UserStatus.Deleted)]
    public async Task InactiveUserWithRightPassword_ReturnsTheSameResultAsAWrongPassword(UserStatus status)
    {
        var pending = await Create(new FakeCredentials(UserWith(status)))
            .LoginAsync(Email, Password, Ip, CancellationToken.None);
        var wrong = await Create(new FakeCredentials(UserWith()))
            .LoginAsync(Email, "wrong password", Ip, CancellationToken.None);

        Assert.Equal(wrong, pending);
    }

    [Fact]
    public async Task Email_IsNormalizedBeforeTheLookup()
    {
        var users = new FakeCredentials(UserWith());

        await Create(users).LoginAsync("  User@Example.COM ", Password, Ip, CancellationToken.None);

        Assert.Equal(Email, users.LastEmail);
    }

    [Fact]
    public async Task Password_IsNotTrimmed()
    {
        var users = new FakeCredentials(UserWith(password: " padded "));

        var exact = await Create(users).LoginAsync(Email, " padded ", Ip, CancellationToken.None);
        var trimmed = await Create(users).LoginAsync(Email, "padded", Ip, CancellationToken.None);

        Assert.IsType<LoginResult.Success>(exact);
        Assert.IsType<LoginResult.InvalidCredentials>(trimmed);
    }

    [Theory]
    [InlineData(null, Password)]
    [InlineData("not-an-email", Password)]
    [InlineData("user@@@example.com", Password)]
    [InlineData(Email, null)]
    [InlineData(Email, "")]
    public async Task InvalidBody_ReturnsInvalidRequestWithoutTouchingTheDatabaseOrTheHasher(
        string? email, string? password)
    {
        var users = new FakeCredentials(UserWith());

        var result = await Create(users).LoginAsync(email, password, Ip, CancellationToken.None);

        Assert.IsType<LoginResult.InvalidRequest>(result);
        Assert.False(users.Called);
        Assert.Equal(0, _hasher.VerifyCalls);
    }

    [Fact]
    public async Task RepositoryThrows_ReturnsUnavailable()
    {
        var users = new FakeCredentials(null) { Failure = new InvalidOperationException("db down") };

        var result = await Create(users).LoginAsync(Email, Password, Ip, CancellationToken.None);

        Assert.IsType<LoginResult.Unavailable>(result);
    }

    [Fact]
    public async Task HasherThrows_ReturnsUnavailable()
    {
        var result = await Create(new FakeCredentials(UserWith()), hasher: new ThrowingHasher())
            .LoginAsync(Email, Password, Ip, CancellationToken.None);

        Assert.IsType<LoginResult.Unavailable>(result);
    }

    [Fact]
    public async Task SigningThrows_ReturnsUnavailableWithNoTokens()
    {
        var result = await Create(new FakeCredentials(UserWith()), tokens: new FailingTokenIssuer())
            .LoginAsync(Email, Password, Ip, CancellationToken.None);

        Assert.IsType<LoginResult.Unavailable>(result);
    }

    [Fact]
    public async Task Cancellation_IsNotSwallowedAsUnavailable()
    {
        var users = new FakeCredentials(null) { Failure = new OperationCanceledException() };

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            Create(users).LoginAsync(Email, Password, Ip, CancellationToken.None));
    }

    [Fact]
    public async Task UnknownEmail_IsLoggedUnderItsPseudonymNotNull()
    {
        await Create(new FakeCredentials(null)).LoginAsync(Email, Password, Ip, CancellationToken.None);

        var entry = Assert.Single(_logger.Entries);
        Assert.Equal(AuthAuditEvents.LoginFailed, entry.Event);
        Assert.Equal(_logger.UnknownUserId(EmailNormalizer.Normalize(Email)), entry.Fields.UserId);
        Assert.Equal("unknown_user", entry.Fields.Reason);
    }

    private async Task<LoginResult> FailTimes(int times, FakeCredentials? users = null)
    {
        LoginResult last = new LoginResult.Unavailable();
        for (var i = 0; i < times; i++)
        {
            last = await Create(users ?? new FakeCredentials(UserWith()))
                .LoginAsync(Email, "wrong password", Ip, CancellationToken.None);
        }

        return last;
    }

    [Fact]
    public async Task FiveFailures_ThenTheSixthAttemptIsBlockedWithRetryAfter()
    {
        await FailTimes(5);

        var result = await Create(new FakeCredentials(UserWith()))
            .LoginAsync(Email, "wrong password", Ip, CancellationToken.None);

        var limited = Assert.IsType<LoginResult.FailureLimited>(result);
        Assert.Equal(TimeSpan.FromMinutes(15), limited.RetryAfter);
    }

    [Fact]
    public async Task FourFailures_AreStillAnswered401()
    {
        var result = await FailTimes(4);

        Assert.IsType<LoginResult.InvalidCredentials>(result);
    }

    [Fact]
    public async Task WhileBlocked_TheCorrectPasswordIsStillRefused()
    {
        await FailTimes(5);

        var result = await Create(new FakeCredentials(UserWith()))
            .LoginAsync(Email, Password, Ip, CancellationToken.None);

        Assert.IsType<LoginResult.FailureLimited>(result);
    }

    [Fact]
    public async Task WhileBlocked_NeitherTheDatabaseNorTheHasherIsTouched()
    {
        await FailTimes(5);
        var users = new FakeCredentials(UserWith());
        int verifyBefore = _hasher.VerifyCalls;

        await Create(users).LoginAsync(Email, Password, Ip, CancellationToken.None);

        Assert.False(users.Called);
        Assert.Equal(verifyBefore, _hasher.VerifyCalls);
    }

    [Fact]
    public async Task WhileBlocked_FurtherAttemptsDoNotExtendTheBlock()
    {
        await FailTimes(5);
        _time.Advance(TimeSpan.FromMinutes(10));
        await Create(new FakeCredentials(UserWith())).LoginAsync(Email, Password, Ip, CancellationToken.None);

        var result = await Create(new FakeCredentials(UserWith()))
            .LoginAsync(Email, Password, Ip, CancellationToken.None);

        Assert.Equal(TimeSpan.FromMinutes(5), Assert.IsType<LoginResult.FailureLimited>(result).RetryAfter);
    }

    [Fact]
    public async Task AfterTheWindow_LoginWorksAgain()
    {
        await FailTimes(5);
        _time.Advance(TimeSpan.FromMinutes(15));

        var result = await Create(new FakeCredentials(UserWith()))
            .LoginAsync(Email, Password, Ip, CancellationToken.None);

        Assert.IsType<LoginResult.Success>(result);
    }

    [Fact]
    public async Task OtherIp_IsNotBlocked()
    {
        await FailTimes(5);

        var result = await Create(new FakeCredentials(UserWith()))
            .LoginAsync(Email, Password, "10.0.0.2", CancellationToken.None);

        Assert.IsType<LoginResult.Success>(result);
    }

    [Fact]
    public async Task OtherEmail_IsNotBlocked()
    {
        await FailTimes(5);

        var result = await Create(new FakeCredentials(UserWith()))
            .LoginAsync("other@example.com", Password, Ip, CancellationToken.None);

        Assert.IsType<LoginResult.Success>(result);
    }

    [Fact]
    public async Task CorrectLogins_AreNeverCounted()
    {
        for (var i = 0; i < 10; i++)
        {
            var ok = await Create(new FakeCredentials(UserWith()))
                .LoginAsync(Email, Password, Ip, CancellationToken.None);
            Assert.IsType<LoginResult.Success>(ok);
        }
    }

    [Fact]
    public async Task UnknownEmail_CountsLikeAWrongPassword()
    {
        for (var i = 0; i < 5; i++)
        {
            await Create(new FakeCredentials(null)).LoginAsync(Email, Password, Ip, CancellationToken.None);
        }

        var result = await Create(new FakeCredentials(null)).LoginAsync(Email, Password, Ip, CancellationToken.None);

        Assert.IsType<LoginResult.FailureLimited>(result);
    }

    [Fact]
    public async Task PendingUser_CountsLikeAWrongPassword()
    {
        var pending = new FakeCredentials(UserWith(UserStatus.Pending));
        for (var i = 0; i < 5; i++)
        {
            await Create(pending).LoginAsync(Email, Password, Ip, CancellationToken.None);
        }

        var result = await Create(pending).LoginAsync(Email, Password, Ip, CancellationToken.None);

        Assert.IsType<LoginResult.FailureLimited>(result);
    }

    [Fact]
    public async Task InfrastructureErrors_AreNotCounted()
    {
        var down = new FakeCredentials(null) { Failure = new InvalidOperationException("db down") };
        for (var i = 0; i < 6; i++)
        {
            Assert.IsType<LoginResult.Unavailable>(
                await Create(down).LoginAsync(Email, Password, Ip, CancellationToken.None));
        }
    }

    [Fact]
    public async Task Blocked_UnknownEmail_IsAuditedUnderThePseudonym()
    {
        await FailTimes(5, new FakeCredentials(null));

        await Create(new FakeCredentials(null)).LoginAsync(Email, Password, Ip, CancellationToken.None);

        var entry = Assert.Single(_logger.Entries, e => e.Event == AuthAuditEvents.LoginFailureLimited);
        Assert.Equal(_logger.UnknownUserId(EmailNormalizer.Normalize(Email)), entry.Fields.UserId);
    }

    [Fact]
    public async Task Blocked_IsAuditedWithoutEmailOrIp()
    {
        await FailTimes(5);

        await Create(new FakeCredentials(UserWith())).LoginAsync(Email, Password, Ip, CancellationToken.None);

        var entry = Assert.Single(_logger.Entries, e => e.Event == AuthAuditEvents.LoginFailureLimited);
        Assert.Equal(_userId.ToString(), entry.Fields.UserId?.ToString());
        Assert.DoesNotContain(Email, _logger.Text);
        Assert.DoesNotContain(Ip, _logger.Text);
    }

    [Fact]
    public async Task Logs_NeverContainEmailPasswordHashOrTokens()
    {
        var success = await Create(new FakeCredentials(UserWith()))
            .LoginAsync(Email, Password, Ip, CancellationToken.None);
        await Create(new FakeCredentials(null)).LoginAsync(Email, Password, Ip, CancellationToken.None);
        await Create(new FakeCredentials(UserWith())).LoginAsync(Email, "wrong password", Ip, CancellationToken.None);
        await Create(new FakeCredentials(UserWith()), hasher: new ThrowingHasher())
            .LoginAsync(Email, Password, Ip, CancellationToken.None);

        string logs = _logger.Text;
        var tokens = Assert.IsType<LoginResult.Success>(success);

        Assert.NotEmpty(logs);
        Assert.DoesNotContain(Email, logs);
        Assert.DoesNotContain(Password, logs);
        Assert.DoesNotContain("wrong password", logs);
        Assert.DoesNotContain(_hasher.Hash(Password), logs);
        Assert.DoesNotContain(tokens.Tokens.Access, logs);
        Assert.DoesNotContain(tokens.Tokens.Refresh, logs);
    }

    private sealed class FakeCredentials(LoginUser? user) : IUserCredentialsRepository
    {
        public string? LastEmail { get; private set; }
        public bool Called { get; private set; }
        public Exception? Failure { get; init; }

        public Task<LoginUser?> FindByEmailAsync(string normalizedEmail, CancellationToken ct)
        {
            Called = true;
            LastEmail = normalizedEmail;
            return Failure is null ? Task.FromResult(user) : Task.FromException<LoginUser?>(Failure);
        }
    }

    private sealed class ThrowingHasher : IPasswordHasher
    {
        public string Hash(string password) => "hash";
        public bool Verify(string password, string hash) => throw new InvalidOperationException("hasher");
    }
}

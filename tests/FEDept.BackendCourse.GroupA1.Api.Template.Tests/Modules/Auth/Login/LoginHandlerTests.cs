using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Jwt;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Login;

public class LoginHandlerTests
{
    private const string Email = "user@example.com";
    private const string Password = "correct horse";

    private readonly Guid _userId = Guid.NewGuid();
    private readonly FakePasswordHasher _hasher = new();
    private readonly CapturingLogger _logger = new();

    private readonly JwtService _jwt = new(
        Options.Create(new JwtOptions
        {
            AccessSecret = "access-secret-access-secret-access-1234",
            RefreshSecret = "refresh-secret-refresh-secret-refresh-1234",
            Issuer = "test-issuer",
            Audience = "test-audience",
        }),
        new FakeTimeProvider(DateTimeOffset.UtcNow));

    private LoginUser UserWith(UserStatus status = UserStatus.Active, string password = Password) =>
        new(_userId, _hasher.Hash(password), status);

    private LoginHandler Create(
        FakeCredentials users, IPasswordHasher? hasher = null, IJwtService? jwt = null) =>
        new(users, hasher ?? _hasher, jwt ?? _jwt, new DummyPasswordHash(_hasher), _logger);

    [Fact]
    public async Task ActiveUserWithRightPassword_ReturnsBothTokensForThatUser()
    {
        var result = await Create(new FakeCredentials(UserWith()))
            .LoginAsync(Email, Password, CancellationToken.None);

        var success = Assert.IsType<LoginResult.Success>(result);
        Assert.Equal(_userId, _jwt.ValidateAccess(success.Access).UserId);
        Assert.Equal(_userId, _jwt.ValidateRefresh(success.Refresh).UserId);
    }

    [Fact]
    public async Task UnknownEmail_ReturnsInvalidCredentialsAndStillVerifiesOnce()
    {
        var result = await Create(new FakeCredentials(null))
            .LoginAsync(Email, Password, CancellationToken.None);

        Assert.IsType<LoginResult.InvalidCredentials>(result);
        Assert.Equal(1, _hasher.VerifyCalls);
    }

    [Fact]
    public async Task WrongPassword_ReturnsInvalidCredentials()
    {
        var result = await Create(new FakeCredentials(UserWith()))
            .LoginAsync(Email, "wrong password", CancellationToken.None);

        Assert.IsType<LoginResult.InvalidCredentials>(result);
        Assert.Equal(1, _hasher.VerifyCalls);
    }

    [Fact]
    public async Task PendingUserWithRightPassword_ReturnsTheSameResultAsAWrongPassword()
    {
        var pending = await Create(new FakeCredentials(UserWith(UserStatus.Pending)))
            .LoginAsync(Email, Password, CancellationToken.None);
        var wrong = await Create(new FakeCredentials(UserWith()))
            .LoginAsync(Email, "wrong password", CancellationToken.None);

        Assert.Equal(wrong, pending);
    }

    [Fact]
    public async Task Email_IsNormalizedBeforeTheLookup()
    {
        var users = new FakeCredentials(UserWith());

        await Create(users).LoginAsync("  User@Example.COM ", Password, CancellationToken.None);

        Assert.Equal(Email, users.LastEmail);
    }

    [Fact]
    public async Task Password_IsNotTrimmed()
    {
        var users = new FakeCredentials(UserWith(password: " padded "));

        var exact = await Create(users).LoginAsync(Email, " padded ", CancellationToken.None);
        var trimmed = await Create(users).LoginAsync(Email, "padded", CancellationToken.None);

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

        var result = await Create(users).LoginAsync(email, password, CancellationToken.None);

        Assert.IsType<LoginResult.InvalidRequest>(result);
        Assert.False(users.Called);
        Assert.Equal(0, _hasher.VerifyCalls);
    }

    [Fact]
    public async Task RepositoryThrows_ReturnsUnavailable()
    {
        var users = new FakeCredentials(null) { Failure = new InvalidOperationException("db down") };

        var result = await Create(users).LoginAsync(Email, Password, CancellationToken.None);

        Assert.IsType<LoginResult.Unavailable>(result);
    }

    [Fact]
    public async Task HasherThrows_ReturnsUnavailable()
    {
        var result = await Create(new FakeCredentials(UserWith()), hasher: new ThrowingHasher())
            .LoginAsync(Email, Password, CancellationToken.None);

        Assert.IsType<LoginResult.Unavailable>(result);
    }

    [Fact]
    public async Task SigningThrows_ReturnsUnavailableWithNoTokens()
    {
        var result = await Create(new FakeCredentials(UserWith()), jwt: new ThrowingJwt())
            .LoginAsync(Email, Password, CancellationToken.None);

        Assert.IsType<LoginResult.Unavailable>(result);
    }

    [Fact]
    public async Task Cancellation_IsNotSwallowedAsUnavailable()
    {
        var users = new FakeCredentials(null) { Failure = new OperationCanceledException() };

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            Create(users).LoginAsync(Email, Password, CancellationToken.None));
    }

    [Fact]
    public async Task Logs_NeverContainEmailPasswordHashOrTokens()
    {
        var success = await Create(new FakeCredentials(UserWith()))
            .LoginAsync(Email, Password, CancellationToken.None);
        await Create(new FakeCredentials(null)).LoginAsync(Email, Password, CancellationToken.None);
        await Create(new FakeCredentials(UserWith())).LoginAsync(Email, "wrong password", CancellationToken.None);
        await Create(new FakeCredentials(UserWith()), hasher: new ThrowingHasher())
            .LoginAsync(Email, Password, CancellationToken.None);

        string logs = _logger.Text;
        var tokens = Assert.IsType<LoginResult.Success>(success);

        Assert.NotEmpty(logs);
        Assert.DoesNotContain(Email, logs);
        Assert.DoesNotContain(Password, logs);
        Assert.DoesNotContain("wrong password", logs);
        Assert.DoesNotContain(_hasher.Hash(Password), logs);
        Assert.DoesNotContain(tokens.Access, logs);
        Assert.DoesNotContain(tokens.Refresh, logs);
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

    private sealed class ThrowingJwt : IJwtService
    {
        public string IssueAccess(Guid userId) => throw new InvalidOperationException("signing");
        public string IssueRefresh(Guid userId) => throw new InvalidOperationException("signing");
        public JwtCheckResult ValidateAccess(string? token) => throw new NotSupportedException();
        public JwtCheckResult ValidateRefresh(string? token) => throw new NotSupportedException();
    }

    private sealed class CapturingLogger : ILogger<LoginHandler>
    {
        private readonly List<string> _lines = [];

        public string Text => string.Join("\n", _lines);

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            _lines.Add(formatter(state, exception));
            if (state is IEnumerable<KeyValuePair<string, object?>> pairs)
            {
                _lines.AddRange(pairs.Select(p => $"{p.Key}={p.Value}"));
            }

            if (exception is not null)
            {
                _lines.Add(exception.ToString());
            }
        }
    }
}

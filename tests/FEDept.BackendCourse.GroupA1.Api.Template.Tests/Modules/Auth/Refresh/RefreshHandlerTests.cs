using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Jwt;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Refresh;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Session;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Refresh;

public class RefreshHandlerTests
{
    private readonly Guid _userId = Guid.NewGuid();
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

    private RefreshHandler Create(FakeStatuses users, ITokenPairIssuer? issuer = null) =>
        new(new SessionVerifier(_jwt, users), issuer ?? new TokenPairIssuer(_jwt), _logger);

    [Fact]
    public async Task ValidRefreshTokenOfActiveUser_ReturnsNewTokensForThatUser()
    {
        var result = await Create(new FakeStatuses(UserStatus.Active))
            .RefreshAsync(_jwt.IssueRefresh(_userId), CancellationToken.None);

        var success = Assert.IsType<RefreshResult.Success>(result);
        Assert.Equal(_userId, _jwt.ValidateAccess(success.Tokens.Access).UserId);
        Assert.Equal(_userId, _jwt.ValidateRefresh(success.Tokens.Refresh).UserId);
        Assert.Contains(AuthAuditEvents.RefreshSucceeded, _logger.Text);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-jwt")]
    public async Task MissingOrGarbageToken_IsInvalidSession(string? token)
    {
        var result = await Create(new FakeStatuses(UserStatus.Active))
            .RefreshAsync(token, CancellationToken.None);

        Assert.IsType<RefreshResult.InvalidSession>(result);
        Assert.Contains(AuthAuditEvents.RefreshRejected, _logger.Text);
    }

    [Fact]
    public async Task AccessTokenInsteadOfRefresh_IsInvalidSession()
    {
        var result = await Create(new FakeStatuses(UserStatus.Active))
            .RefreshAsync(_jwt.IssueAccess(_userId), CancellationToken.None);

        Assert.IsType<RefreshResult.InvalidSession>(result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(UserStatus.Pending)]
    public async Task UnknownOrPendingUser_IsTheSameInvalidSessionAsABadToken(UserStatus? status)
    {
        var bad = await Create(new FakeStatuses(UserStatus.Active)).RefreshAsync("garbage", CancellationToken.None);

        var result = await Create(new FakeStatuses(status))
            .RefreshAsync(_jwt.IssueRefresh(_userId), CancellationToken.None);

        Assert.Equal(bad, result);
    }

    [Fact]
    public async Task DatabaseFailure_IsUnavailableAndLogged()
    {
        var result = await Create(new FakeStatuses(new InvalidOperationException("db down")))
            .RefreshAsync(_jwt.IssueRefresh(_userId), CancellationToken.None);

        Assert.IsType<RefreshResult.Unavailable>(result);
        Assert.Contains(AuthAuditEvents.RefreshUnavailable, _logger.Text);
    }

    [Fact]
    public async Task SigningFailure_IsUnavailable()
    {
        var result = await Create(new FakeStatuses(UserStatus.Active), new ThrowingIssuer())
            .RefreshAsync(_jwt.IssueRefresh(_userId), CancellationToken.None);

        Assert.IsType<RefreshResult.Unavailable>(result);
        Assert.Contains(AuthAuditEvents.RefreshUnavailable, _logger.Text);
    }

    [Fact]
    public async Task Cancellation_IsNotSwallowed()
    {
        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            Create(new FakeStatuses(new OperationCanceledException()))
                .RefreshAsync(_jwt.IssueRefresh(_userId), CancellationToken.None));
    }

    [Fact]
    public async Task Logs_NeverContainTheTokenOrTheUserIdOnRejection()
    {
        string token = _jwt.IssueRefresh(_userId);

        await Create(new FakeStatuses((UserStatus?)null)).RefreshAsync(token, CancellationToken.None);

        Assert.DoesNotContain(token, _logger.Text);
        Assert.DoesNotContain(_userId.ToString(), _logger.Text);
    }

    private sealed class ThrowingIssuer : ITokenPairIssuer
    {
        public TokenPair Issue(Guid userId) => throw new InvalidOperationException("signing");
    }

    private sealed class FakeStatuses : IUserStatusRepository
    {
        private readonly UserStatus? _status;
        private readonly Exception? _failure;

        public FakeStatuses(UserStatus? status) => _status = status;

        public FakeStatuses(Exception failure) => _failure = failure;

        public Task<UserStatus?> FindStatusByIdAsync(Guid userId, CancellationToken ct) =>
            _failure is null ? Task.FromResult(_status) : Task.FromException<UserStatus?>(_failure);
    }

    private sealed class CapturingLogger : ILogger<RefreshHandler>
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

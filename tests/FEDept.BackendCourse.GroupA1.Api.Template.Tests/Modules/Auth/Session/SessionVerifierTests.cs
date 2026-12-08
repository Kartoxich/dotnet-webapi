using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Jwt;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Session;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Session;

public class SessionVerifierTests
{
    private readonly Guid _userId = Guid.NewGuid();
    private readonly FakeClock _clock = new();
    private readonly JwtService _jwt;

    public SessionVerifierTests() => _jwt = new JwtService(
        Options.Create(new JwtOptions
        {
            AccessSecret = "access-secret-access-secret-access-1234",
            RefreshSecret = "refresh-secret-refresh-secret-refresh-1234",
            Issuer = "test-issuer",
            Audience = "test-audience",
        }),
        _clock.Time);

    private SessionVerifier Create(FakeStatuses users) => new(_jwt, users);

    [Fact]
    public async Task ValidAccessTokenOfActiveUser_ReturnsValid()
    {
        var result = await Create(new FakeStatuses(UserStatus.Active))
            .VerifyAccessAsync(_jwt.IssueAccess(_userId), CancellationToken.None);

        Assert.Equal(new SessionResult.Valid(_userId), result);
    }

    [Fact]
    public async Task ValidRefreshTokenOfActiveUser_ReturnsValid()
    {
        var result = await Create(new FakeStatuses(UserStatus.Active))
            .VerifyRefreshAsync(_jwt.IssueRefresh(_userId), CancellationToken.None);

        Assert.Equal(new SessionResult.Valid(_userId), result);
    }

    [Fact]
    public async Task RefreshTokenUsedAsAccess_FailsSignatureAndDoesNotTouchTheDatabase()
    {
        var users = new FakeStatuses(UserStatus.Active);

        var result = await Create(users).VerifyAccessAsync(_jwt.IssueRefresh(_userId), CancellationToken.None);

        Assert.Equal(new SessionResult.Invalid(TokenFailure.Signature), result);
        Assert.Equal(0, users.Calls);
    }

    [Fact]
    public async Task AccessTokenUsedAsRefresh_FailsSignature()
    {
        var result = await Create(new FakeStatuses(UserStatus.Active))
            .VerifyRefreshAsync(_jwt.IssueAccess(_userId), CancellationToken.None);

        Assert.Equal(new SessionResult.Invalid(TokenFailure.Signature), result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task MissingToken_IsInvalidMissing(string? token)
    {
        var users = new FakeStatuses(UserStatus.Active);

        var result = await Create(users).VerifyAccessAsync(token, CancellationToken.None);

        Assert.Equal(new SessionResult.Invalid(TokenFailure.Missing), result);
        Assert.Equal(0, users.Calls);
    }

    [Fact]
    public async Task GarbageToken_IsInvalidMalformed()
    {
        var result = await Create(new FakeStatuses(UserStatus.Active))
            .VerifyAccessAsync("not-a-jwt", CancellationToken.None);

        Assert.Equal(new SessionResult.Invalid(TokenFailure.Malformed), result);
    }

    [Fact]
    public async Task ExpiredToken_IsInvalidExpiredAndDoesNotTouchTheDatabase()
    {
        var users = new FakeStatuses(UserStatus.Active);
        string token = _jwt.IssueAccess(_userId);
        _clock.Time.Advance(JwtService.AccessLifetime + TimeSpan.FromMinutes(5));

        var result = await Create(users).VerifyAccessAsync(token, CancellationToken.None);

        Assert.Equal(new SessionResult.Invalid(TokenFailure.Expired), result);
        Assert.Equal(0, users.Calls);
    }

    [Fact]
    public async Task UnknownUser_IsInvalidUserInactive()
    {
        var result = await Create(new FakeStatuses((UserStatus?)null))
            .VerifyAccessAsync(_jwt.IssueAccess(_userId), CancellationToken.None);

        Assert.Equal(new SessionResult.Invalid(TokenFailure.UserInactive), result);
    }

    [Fact]
    public async Task PendingUserWithValidToken_IsInvalidUserInactive()
    {
        var result = await Create(new FakeStatuses(UserStatus.Pending))
            .VerifyRefreshAsync(_jwt.IssueRefresh(_userId), CancellationToken.None);

        Assert.Equal(new SessionResult.Invalid(TokenFailure.UserInactive), result);
    }

    [Fact]
    public async Task RepositoryFailure_IsUnavailableWithTheError()
    {
        var failure = new InvalidOperationException("db down");

        var result = await Create(new FakeStatuses(failure))
            .VerifyAccessAsync(_jwt.IssueAccess(_userId), CancellationToken.None);

        Assert.Same(failure, Assert.IsType<SessionResult.Unavailable>(result).Error);
    }

    [Fact]
    public async Task Cancellation_IsNotSwallowed()
    {
        var users = new FakeStatuses(new OperationCanceledException());

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            Create(users).VerifyAccessAsync(_jwt.IssueAccess(_userId), CancellationToken.None));
    }

    [Fact]
    public async Task LooksUpTheUserFromTheTokenSubject()
    {
        var users = new FakeStatuses(UserStatus.Active);

        await Create(users).VerifyAccessAsync(_jwt.IssueAccess(_userId), CancellationToken.None);

        Assert.Equal(_userId, users.LastId);
    }

    private sealed class FakeClock
    {
        public FakeTimeProvider Time { get; } = new(DateTimeOffset.UtcNow);
    }

    private sealed class FakeStatuses : IUserStatusRepository
    {
        private readonly UserStatus? _status;
        private readonly Exception? _failure;

        public FakeStatuses(UserStatus? status) => _status = status;

        public FakeStatuses(Exception failure) => _failure = failure;

        public int Calls { get; private set; }
        public Guid? LastId { get; private set; }

        public Task<UserStatus?> FindStatusByIdAsync(Guid userId, CancellationToken ct)
        {
            Calls++;
            LastId = userId;
            return _failure is null ? Task.FromResult(_status) : Task.FromException<UserStatus?>(_failure);
        }
    }
}

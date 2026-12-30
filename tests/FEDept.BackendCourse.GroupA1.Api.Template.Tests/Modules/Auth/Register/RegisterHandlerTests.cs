using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Challenges;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Register;

public class RegisterHandlerTests
{
    private static readonly IOptions<CodeOptions> Options = Microsoft.Extensions.Options.Options.Create(
        new CodeOptions
        {
            PerMinute = 10, Key = "test-key-0123456789abcdef",
        });

    private static IOptions<RegistrationOptions> RegistrationOpts(
        bool requireConfirmation, string method = "otp") =>
        Microsoft.Extensions.Options.Options.Create(
            new RegistrationOptions
            {
                PerMinute = 5, RequireConfirmation = requireConfirmation, Method = method,
            });

    private static RegisterHandler Build(
        FakeUsers u,
        IEmailSender mail,
        FakeChallenges? c = null,
        FakeUnitOfWork? w = null,
        bool requireConfirmation = true,
        string method = "otp")
    {
        w ??= new FakeUnitOfWork();

        var delivery = new ChallengeDelivery(c ?? new FakeChallenges(), TestMailer.Create(mail), w, Options,
            RegistrationOpts(requireConfirmation, method), new FixedTime(), new CapturingAudit());

        return new RegisterHandler(
            u, delivery, new FakePasswordHasher(), w,
            RegistrationOpts(requireConfirmation, method), new CapturingAudit());
    }

    [Fact]
    public async Task RegisterAsync_MagicLink_SendsALinkAndNoAttemptId()
    {
        var mail = new FakeEmailSender();
        var c = new FakeChallenges();

        RegisterResult r = await Build(new FakeUsers(), mail, c, method: "magic_link")
            .RegisterAsync("user@example.com", "secret12", default);

        var pending = Assert.IsType<RegisterResult.Pending>(r);
        Assert.Equal(ChallengeMethod.MagicLink, c.LastMethod);
        Assert.Equal(ChallengeMethod.MagicLink, mail.Sent[0].Method);
        Assert.DoesNotContain('+', mail.Sent[0].Secret);
        Assert.DoesNotContain('/', mail.Sent[0].Secret);
        Assert.NotEqual(Guid.Empty, pending.Ticket.AttemptId);
    }

    [Fact]
    public async Task RegisterAsync_MailsOneMessageCarryingEverythingTheSenderNeeds()
    {
        var mail = new FakeEmailSender();
        var u = new FakeUsers();

        RegisterResult r = await Build(u, mail)
            .RegisterAsync("User@Example.com", "secret12", default);

        Assert.IsType<RegisterResult.Pending>(r);
        Assert.Single(mail.Sent);

        ConfirmationMessage sent = mail.Sent[0];
        Assert.Equal("user@example.com", sent.Email);
        Assert.Equal(ChallengeMethod.Otp, sent.Method);
        Assert.Matches("^[0-9]{6}$", sent.Secret);
        Assert.Equal(TimeSpan.FromMinutes(10), sent.Ttl);
        Assert.NotEqual(Guid.Empty, Assert.IsType<RegisterResult.Pending>(r).Ticket.AttemptId);
    }

    [Fact]
    public async Task RegisterAsync_ReturnsATicketWithoutTheSecret()
    {
        var mail = new FakeEmailSender();

        RegisterResult r = await Build(new FakeUsers(), mail)
            .RegisterAsync("user@example.com", "secret12", default);

        ConfirmationTicket ticket = Assert.IsType<RegisterResult.Pending>(r).Ticket;
        Assert.Equal(TimeSpan.FromMinutes(10), ticket.Ttl);
        Assert.Equal(TimeSpan.FromSeconds(60), ticket.ResendAfter);
        Assert.True(ticket.ExpiresAt > DateTimeOffset.UtcNow);

        Assert.DoesNotContain(mail.Sent[0].Secret,
            System.Text.Json.JsonSerializer.Serialize(ticket));
    }

    [Fact]
    public async Task RegisterAsync_ConfirmationRequired_CreatesAPendingUser()
    {
        var u = new FakeUsers();

        RegisterResult r = await Build(u, new FakeEmailSender())
            .RegisterAsync("user@example.com", "secret12", default);

        Assert.IsType<RegisterResult.Pending>(r);
        Assert.Equal(UserStatus.Pending, u.CreatedStatus);
    }

    [Fact]
    public async Task RegisterAsync_ConfirmationOff_CreatesAnActiveUserAndSendsNoMail()
    {
        var u = new FakeUsers();
        var mail = new FakeEmailSender();
        var challenges = new FakeChallenges();
        var w = new FakeUnitOfWork();

        RegisterResult r = await Build(u, mail, challenges, w, requireConfirmation: false)
            .RegisterAsync("user@example.com", "secret12", default);

        var created = Assert.IsType<RegisterResult.Created>(r);
        Assert.Equal(u.AddedId, created.Id);
        Assert.Equal("user@example.com", created.Email);
        Assert.Equal(UserStatus.Active, u.CreatedStatus);
        Assert.Empty(mail.Sent);
        Assert.Equal(0, challenges.IssueCalls);
        Assert.Equal(1, w.SaveCount);
    }

    [Fact]
    public async Task RegisterAsync_MailFails_ReturnsMailFailedAndKeepsTheUserPending()
    {
        var u = new FakeUsers();
        var w = new FakeUnitOfWork();

        RegisterResult r = await Build(u, new BrokenEmailSender(), w: w)
            .RegisterAsync("user@example.com", "secret12", default);

        Assert.IsType<RegisterResult.MailFailed>(r);
        Assert.NotEqual(Guid.Empty, u.AddedId);
        Assert.Equal(2, w.SaveCount);
    }

    [Fact]
    public async Task RegisterAsync_MailFails_TheUserAndChallengeAreNotSaved()
    {
        var u = new FakeUsers();
        var challenges = new FakeChallenges();
        var w = new FakeUnitOfWork();

        RegisterResult r = await Build(u, new BrokenEmailSender(), challenges, w)
            .RegisterAsync("user@example.com", "secret12", default);

        Assert.IsType<RegisterResult.MailFailed>(r);
        Assert.True(u.AddCalled);
        Assert.Equal(1, challenges.IssueCalls);
    }

    [Fact]
    public async Task RegisterAsync_ChallengeThrottled_ReportsTheEmailAsTaken()
    {
        var challenges = new FakeChallenges
        {
            IssueResult = CodeIssue.Throttled, LatestSentAt = FixedTime.Now.AddSeconds(1),
        };
        var w = new FakeUnitOfWork();

        RegisterResult r = await Build(new FakeUsers(), new FakeEmailSender(), challenges, w)
            .RegisterAsync("user@example.com", "secret12", default);

        Assert.IsType<RegisterResult.EmailTaken>(r);

        Assert.Equal(1, w.SaveCount);
    }

    [Fact]
    public async Task RegisterAsync_ChallengeThrottled_SendsNoMail()
    {
        var mail = new FakeEmailSender();

        var challenges = new FakeChallenges
        {
            IssueResult = CodeIssue.Throttled, LatestSentAt = FixedTime.Now.AddSeconds(1),
        };

        await Build(new FakeUsers(), mail, challenges)
            .RegisterAsync("user@example.com", "secret12", default);

        Assert.Empty(mail.Sent);
    }

    [Fact]
    public async Task RegisterAsync_AfterMailSucceeded_SavesOnce()
    {
        var w = new FakeUnitOfWork();

        RegisterResult r = await Build(new FakeUsers(), new FakeEmailSender(), w: w)
            .RegisterAsync("user@example.com", "secret12", default);

        Assert.IsType<RegisterResult.Pending>(r);
        Assert.Equal(2, w.SaveCount);
    }

    [Fact]
    public async Task RegisterAsync_EmailAlreadyExists_ReportsItWithoutTouchingTheChallenges()
    {
        var u = new FakeUsers { IdByEmail = Guid.NewGuid() };
        var challenges = new FakeChallenges();
        var w = new FakeUnitOfWork();

        RegisterResult r = await Build(u, new FakeEmailSender(), challenges, w)
            .RegisterAsync("user@example.com", "secret12", default);

        Assert.IsType<RegisterResult.EmailTaken>(r);

        Assert.False(u.AddCalled);
        Assert.Equal(0, challenges.IssueCalls);
        Assert.Equal(0, w.SaveCount);
        Assert.Equal(0, w.TransactionCount);
    }

    [Fact]
    public async Task RegisterAsync_UniqueViolationOnSave_ReportsTheEmailAsTaken()
    {
        var w = new FakeUnitOfWork
        {
            SaveFailure = new DbUpdateException("save failed",
                new PostgresException("duplicate key", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation))
        };

        RegisterResult r = await Build(new FakeUsers(), new FakeEmailSender(), w: w, requireConfirmation: false)
            .RegisterAsync("user@example.com", "secret12", default);

        Assert.IsType<RegisterResult.EmailTaken>(r);

        Assert.Equal(1, w.SaveCount);
    }

    [Fact]
    public async Task RegisterAsync_UniqueViolationOnThePendingPath_ReportsTheEmailAsTaken()
    {
        var w = new FakeUnitOfWork
        {
            SaveFailure = new DbUpdateException("save failed",
                new PostgresException("duplicate key", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation))
        };

        RegisterResult r = await Build(new FakeUsers(), new FakeEmailSender(), w: w)
            .RegisterAsync("user@example.com", "secret12", default);

        Assert.IsType<RegisterResult.EmailTaken>(r);

        Assert.Equal(1, w.SaveCount);
    }

    [Fact]
    public async Task RegisterAsync_SaveFailsForAnotherReason_DoesNotBlameTheEmail()
    {
        var w = new FakeUnitOfWork
        {
            SaveFailure = new DbUpdateException("save failed",
                new PostgresException("connection lost", "ERROR", "ERROR", "08006"))
        };

        await Assert.ThrowsAsync<DbUpdateException>(() =>
            Build(new FakeUsers(), new FakeEmailSender(), w: w)
                .RegisterAsync("user@example.com", "secret12", default));
    }

    [Fact]
    public async Task RegisterAsync_Pending_SavesUserAndChallengeTogetherAndMailsTheNewUser()
    {
        var u = new FakeUsers();
        var mail = new FakeEmailSender();
        var challenges = new FakeChallenges();
        var w = new FakeUnitOfWork();

        RegisterResult r = await Build(u, mail, challenges, w)
            .RegisterAsync("user@example.com", "secret12", default);

        Assert.Equal(1, w.TransactionCount);
        Assert.Equal(1, w.CommittedCount);
        Assert.Equal(u.AddedId, challenges.LastUserId);
        Assert.Equal("user@example.com", mail.Sent[0].Email);
        Assert.Equal(challenges.LastIssuedId, Assert.IsType<RegisterResult.Pending>(r).Ticket.AttemptId);
    }
}

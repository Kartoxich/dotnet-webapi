using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Challenges;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Register;

public class PendingRegistrationTests
{
    private static readonly IOptions<CodeOptions> Options = Microsoft.Extensions.Options.Options.Create(
        new CodeOptions
        {
            MaxAttempts = 5, PerMinute = 10,
            TtlMinutes = 10, Key = "test-key-0123456789abcdef",
        });

    private static readonly IOptions<ResendOptions> ResendOpts = Microsoft.Extensions.Options.Options.Create(
        new ResendOptions { CooldownSeconds = 60, PerMinute = 5 });

    private static IOptions<RegistrationOptions> RegistrationOpts(string method = "otp") =>
        Microsoft.Extensions.Options.Options.Create(
            new RegistrationOptions { PerMinute = 5, RequireConfirmation = true, Method = method });

    private static ChallengeDelivery Delivery(
        IEmailSender mail, FakeChallenges challenges, FakeUnitOfWork work, string method = "otp") =>
        new(challenges, TestMailer.Create(mail), work, Options, ResendOpts,
            RegistrationOpts(method), TimeProvider.System, new CapturingAudit());

    private static PendingRegistration Build(
        IEmailSender mail,
        FakeChallenges challenges,
        FakeUnitOfWork work,
        string method = "otp") =>
        new(Delivery(mail, challenges, work, method), work);

    private static User PendingUser() =>
        User.Register("user@example.com", "hash", requireConfirmation: true);

    [Fact]
    public async Task IssueAsync_SavesTheUserThenTheChallengeInOneTransaction()
    {
        var w = new FakeUnitOfWork();
        var challenges = new FakeChallenges();

        ChallengeDeliveryResult result = await Build(new FakeEmailSender(), challenges, w)
            .IssueAsync(PendingUser(), default);

        Assert.IsType<ChallengeDeliveryResult.Sent>(result);
        Assert.Equal(2, w.SaveCount);
        Assert.Equal(1, w.TransactionCount);
        Assert.Equal(1, w.CommittedCount);
        Assert.Equal(1, challenges.IssueCalls);
    }

    [Fact]
    public async Task IssueAsync_IssuesTheChallengeWithNoCooldown()
    {
        var challenges = new FakeChallenges();

        await Build(new FakeEmailSender(), challenges, new FakeUnitOfWork())
            .IssueAsync(PendingUser(), default);

        Assert.Equal(TimeSpan.Zero, challenges.LastCooldown);
    }

    [Fact]
    public async Task IssueAsync_ReturnsTheTicketOfTheRowThatWasStored()
    {
        var mail = new FakeEmailSender();
        var challenges = new FakeChallenges();

        ChallengeDeliveryResult result = await Build(mail, challenges, new FakeUnitOfWork())
            .IssueAsync(PendingUser(), default);

        ConfirmationTicket ticket = Assert.IsType<ChallengeDeliveryResult.Sent>(result).Ticket;
        Assert.Equal(challenges.LastIssuedId, ticket.AttemptId);
        Assert.Equal(TimeSpan.FromMinutes(10), ticket.Ttl);
        Assert.True(ticket.ExpiresAt > DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task IssueAsync_MailFails_ReportsMailFailedAndStillSavedBothRows()
    {
        var w = new FakeUnitOfWork();

        ChallengeDeliveryResult result = await Build(new BrokenEmailSender(), new FakeChallenges(), w)
            .IssueAsync(PendingUser(), default);

        Assert.IsType<ChallengeDeliveryResult.MailFailed>(result);
        Assert.Equal(2, w.SaveCount);
        Assert.Equal(1, w.CommittedCount);
    }

    [Fact]
    public async Task IssueAsync_ChallengeThrottled_ReportsThrottledWithTheCooldown()
    {
        var challenges = new FakeChallenges { IssueResult = CodeIssue.Throttled };

        ChallengeDeliveryResult result = await Build(new FakeEmailSender(), challenges, new FakeUnitOfWork())
            .IssueAsync(PendingUser(), default);

        Assert.Equal(TimeSpan.FromSeconds(60),
            Assert.IsType<ChallengeDeliveryResult.Throttled>(result).RetryAfter);
    }

    [Fact]
    public async Task IssueAsync_ChallengeThrottled_SendsNoMail()
    {
        var mail = new FakeEmailSender();
        var challenges = new FakeChallenges { IssueResult = CodeIssue.Throttled };

        await Build(mail, challenges, new FakeUnitOfWork()).IssueAsync(PendingUser(), default);

        Assert.Empty(mail.Sent);
    }

    [Fact]
    public async Task IssueAsync_MagicLink_SendsALinkTheTokenCanConfirmWith()
    {
        var mail = new FakeEmailSender();
        var challenges = new FakeChallenges();

        ChallengeDeliveryResult result = await Build(mail, challenges, new FakeUnitOfWork(), "magic_link")
            .IssueAsync(PendingUser(), default);

        Assert.Equal(ChallengeMethod.MagicLink, challenges.LastMethod);
        Assert.Equal(ChallengeMethod.MagicLink, mail.Sent[0].Method);
        Assert.NotEqual(Guid.Empty, Assert.IsType<ChallengeDeliveryResult.Sent>(result).Ticket.AttemptId);
    }

    [Fact]
    public async Task IssueAsync_UsesTheEmailOfTheUserItWasGiven()
    {
        var mail = new FakeEmailSender();
        var challenges = new FakeChallenges();
        User user = PendingUser();

        await Build(mail, challenges, new FakeUnitOfWork()).IssueAsync(user, default);

        Assert.Equal(user.Email, mail.Sent[0].Email);
        Assert.Equal(user.Id, challenges.LastUserId);
    }
}

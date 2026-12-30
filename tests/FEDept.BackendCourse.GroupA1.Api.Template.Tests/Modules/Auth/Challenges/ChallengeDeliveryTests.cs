using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Challenges;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Challenges;

public class ChallengeDeliveryTests
{
    private static readonly Guid UserId = Guid.NewGuid();

    private static readonly IOptions<CodeOptions> Options = Microsoft.Extensions.Options.Options.Create(
        new CodeOptions
        {
            PerMinute = 10, Key = "test-key-0123456789abcdef",
        });

    private static IOptions<RegistrationOptions> RegistrationOpts(string method = "otp") =>
        Microsoft.Extensions.Options.Options.Create(
            new RegistrationOptions { PerMinute = 5, RequireConfirmation = true, Method = method });

    private static ChallengeDelivery Build(
        FakeChallenges challenges, IEmailSender mail, string method = "otp") =>
        new(challenges, TestMailer.Create(mail), new FakeUnitOfWork(), Options, RegistrationOpts(method),
            new FixedTime(), new CapturingAudit());

    [Fact]
    public async Task DeliverAsync_Sent_CarriesTheTicketOfTheStoredRow()
    {
        var challenges = new FakeChallenges();

        ChallengeDeliveryResult result = await Build(challenges, new FakeEmailSender())
            .DeliverAsync(UserId, "user@example.com", TimeSpan.FromSeconds(60), default);

        ConfirmationTicket ticket = Assert.IsType<ChallengeDeliveryResult.Sent>(result).Ticket;
        Assert.Equal(challenges.LastIssuedId, ticket.AttemptId);
        Assert.Equal(TimeSpan.FromMinutes(10), ticket.Ttl);
        Assert.Equal(TimeSpan.FromSeconds(60), ticket.ResendAfter);
    }

    [Fact]
    public async Task DeliverAsync_WithinTheCooldown_WaitsOnlyForWhatIsLeft()
    {
        var challenges = new FakeChallenges
        {
            IssueResult = CodeIssue.Throttled, LatestSentAt = FixedTime.Now.AddSeconds(-20),
        };

        ChallengeDeliveryResult result = await Build(challenges, new FakeEmailSender())
            .DeliverAsync(UserId, "user@example.com", TimeSpan.FromSeconds(60), default);

        Assert.Equal(TimeSpan.FromSeconds(40),
            Assert.IsType<ChallengeDeliveryResult.Throttled>(result).RetryAfter);
        Assert.Equal(UserId, challenges.LastUserId);
    }

    [Fact]
    public async Task DeliverAsync_UserNoLongerPending_StoresAndSendsNothing()
    {
        var challenges = new FakeChallenges { IssueResult = CodeIssue.NotPending };
        var mail = new FakeEmailSender();

        ChallengeDeliveryResult result = await Build(challenges, mail)
            .DeliverAsync(UserId, "user@example.com", TimeSpan.Zero, default);

        Assert.IsType<ChallengeDeliveryResult.NotPending>(result);
        Assert.Null(challenges.Added);
        Assert.Empty(mail.Sent);
    }

    [Fact]
    public async Task DeliverAsync_MailsTheSecretThatWasStored()
    {
        var challenges = new FakeChallenges();
        var mail = new FakeEmailSender();

        await Build(challenges, mail).DeliverAsync(UserId, "user@example.com", TimeSpan.Zero, default);

        Assert.Single(mail.Sent);
        Assert.Equal(challenges.LastMethod, mail.Sent[0].Method);
        Assert.Matches("^[0-9]{6}$", mail.Sent[0].Secret);
        Assert.Equal("user@example.com", mail.Sent[0].Email);
        Assert.Equal(mail.Sent[0].Ttl, mail.Sent[0].Ticket.Ttl);
    }

    [Fact]
    public async Task DeliverAsync_Throttled_ReportsTheCooldownAndSendsNothing()
    {
        var mail = new FakeEmailSender();
        var challenges = new FakeChallenges { IssueResult = CodeIssue.Throttled };

        ChallengeDeliveryResult result = await Build(challenges, mail)
            .DeliverAsync(UserId, "user@example.com", TimeSpan.FromSeconds(60), default);

        Assert.Equal(TimeSpan.FromSeconds(60),
            Assert.IsType<ChallengeDeliveryResult.Throttled>(result).RetryAfter);
        Assert.Empty(mail.Sent);
    }

    [Fact]
    public async Task DeliverAsync_MailFails_ReportsMailFailedAndNeverThrows()
    {
        ChallengeDeliveryResult result = await Build(new FakeChallenges(), new BrokenEmailSender())
            .DeliverAsync(UserId, "user@example.com", TimeSpan.Zero, default);

        Assert.IsType<ChallengeDeliveryResult.MailFailed>(result);
    }

    [Fact]
    public async Task DeliverAsync_NeverSavesOnItsOwn()
    {
        var work = new FakeUnitOfWork();

        await Build(new FakeChallenges(), new FakeEmailSender())
            .DeliverAsync(UserId, "user@example.com", TimeSpan.Zero, default);

        Assert.Equal(0, work.SaveCount);
        Assert.Equal(0, work.TransactionCount);
    }

    [Fact]
    public async Task DeliverAsync_MagicLink_MailsAUrlSafeToken()
    {
        var mail = new FakeEmailSender();

        ChallengeDeliveryResult result = await Build(new FakeChallenges(), mail, "magic_link")
            .DeliverAsync(UserId, "user@example.com", TimeSpan.Zero, default);

        Assert.Equal(ChallengeMethod.MagicLink, mail.Sent[0].Method);
        Assert.Equal(43, mail.Sent[0].Secret.Length);
        Assert.Equal(ChallengeMethod.MagicLink,
            Assert.IsType<ChallengeDeliveryResult.Sent>(result).Ticket.Method);
    }

    [Fact]
    public async Task DeliverAsync_NeverPutsTheSecretInTheTicket()
    {
        var mail = new FakeEmailSender();

        ChallengeDeliveryResult result = await Build(new FakeChallenges(), mail)
            .DeliverAsync(UserId, "user@example.com", TimeSpan.Zero, default);

        ConfirmationTicket ticket = Assert.IsType<ChallengeDeliveryResult.Sent>(result).Ticket;
        Assert.DoesNotContain(mail.Sent[0].Secret, System.Text.Json.JsonSerializer.Serialize(ticket));
    }
}

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Challenges;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Resend;
using FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth;

public class ResendHandlerTests
{
    private static readonly Guid UserId = Guid.NewGuid();

    private static readonly IOptions<CodeOptions> Options = Microsoft.Extensions.Options.Options.Create(
        new CodeOptions
        {
            MaxAttempts = 5, PerMinute = 10,
            TtlMinutes = 10, Key = "test-key-0123456789abcdef",
        });

    private static readonly IOptions<ResendOptions> ResendOpts = Microsoft.Extensions.Options.Options.Create(
        new ResendOptions { CooldownSeconds = 60, PerMinute = 5 });

    private static IOptions<RegistrationOptions> RegistrationOpts(string method) =>
        Microsoft.Extensions.Options.Options.Create(
            new RegistrationOptions { PerMinute = 5, RequireConfirmation = true, Method = method });

    private static ChallengeDelivery Delivery(
        FakeChallenges c, IEmailSender mail, string method = "otp") =>
        new(c, TestMailer.Create(mail), Options, ResendOpts, RegistrationOpts(method), TimeProvider.System,
            NullLogger<ChallengeDelivery>.Instance);

    private static ResendHandler Build(
        FakeUsers u, FakeChallenges c, IEmailSender? mail = null, FakeUnitOfWork? w = null,
        string method = "otp") =>
        new(u, Delivery(c, mail ?? new FakeEmailSender(), method), w ?? new FakeUnitOfWork(),
            ResendOpts, NullLogger<ResendHandler>.Instance);

    [Fact]
    public async Task ResendAsync_Issued_MailsExactlyOnceWithSixDigits()
    {
        var mail = new FakeEmailSender();
        ResendResult r = await Build(new FakeUsers { IdByEmail = UserId }, new FakeChallenges(), mail)
            .ResendAsync("User@Example.com", CancellationToken.None);

        Assert.IsType<ResendResult.Accepted>(r);
        Assert.Single(mail.Sent);
        Assert.Equal("user@example.com", mail.Sent[0].Email);
        Assert.Matches("^[0-9]{6}$", mail.Sent[0].Secret);
        Assert.Equal(ChallengeMethod.Otp, mail.Sent[0].Method);
        Assert.Equal(TimeSpan.FromMinutes(10), mail.Sent[0].Ttl);

        ConfirmationTicket ticket = Assert.IsType<ResendResult.Accepted>(r).Ticket!;
        Assert.NotEqual(Guid.Empty, ticket.AttemptId);
        Assert.True(ticket.ExpiresAt > DateTimeOffset.UtcNow);
        Assert.Equal(TimeSpan.FromMinutes(10), ticket.Ttl);
        Assert.Equal(TimeSpan.FromSeconds(60), ticket.ResendAfter);
        Assert.DoesNotContain(mail.Sent[0].Secret,
            System.Text.Json.JsonSerializer.Serialize(ticket));
    }

    [Fact]
    public async Task ResendAsync_Throttled_IsThrottledAndSendsNoMail()
    {
        var mail = new FakeEmailSender();
        ResendResult r = await Build(new FakeUsers { IdByEmail = UserId },
            new FakeChallenges { IssueResult = CodeIssue.Throttled }, mail)
            .ResendAsync("user@example.com", CancellationToken.None);

        var throttled = Assert.IsType<ResendResult.Throttled>(r);
        Assert.Equal(TimeSpan.FromSeconds(60), throttled.RetryAfter);
        Assert.Empty(mail.Sent);
    }

    [Fact]
    public async Task ResendAsync_UnknownOrAlreadyActive_SendsNothing()
    {
        var mail = new FakeEmailSender();
        ResendResult r = await Build(new FakeUsers { IdByEmail = UserId, Pending = false },
            new FakeChallenges(), mail).ResendAsync("ghost@example.com", default);

        Assert.Null(Assert.IsType<ResendResult.Accepted>(r).Ticket);
        Assert.Empty(mail.Sent);
    }

    [Fact]
    public async Task ResendAsync_MailFails_ReturnsMailFailed()
    {
        ResendResult r = await Build(new FakeUsers { IdByEmail = UserId },
                new FakeChallenges(), new BrokenEmailSender())
            .ResendAsync("user@example.com", default);

        Assert.IsType<ResendResult.MailFailed>(r);
    }

    [Fact]
    public async Task ResendAsync_MailSucceeded_SavesOnce()
    {
        var w = new FakeUnitOfWork();

        ResendResult r = await Build(new FakeUsers { IdByEmail = UserId }, new FakeChallenges(), w: w)
            .ResendAsync("user@example.com", default);

        Assert.IsType<ResendResult.Accepted>(r);
        Assert.Equal(1, w.SaveCount);
    }

    [Fact]
    public async Task ResendAsync_Throttled_SavesNothing()
    {
        var w = new FakeUnitOfWork();

        await Build(new FakeUsers { IdByEmail = UserId },
            new FakeChallenges { IssueResult = CodeIssue.Throttled }, w: w)
            .ResendAsync("user@example.com", default);

        Assert.Equal(0, w.SaveCount);
    }

    [Fact]
    public async Task ResendAsync_MagicLink_MailsAUrlSafeTokenAndReportsTheMethod()
    {
        var mail = new FakeEmailSender();
        var c = new FakeChallenges();

        ResendResult r = await Build(new FakeUsers { IdByEmail = UserId }, c, mail, method: "magic_link")
            .ResendAsync("user@example.com", default);

        Assert.IsType<ResendResult.Accepted>(r);
        Assert.Equal(ChallengeMethod.MagicLink, c.LastMethod);
        Assert.Equal(ChallengeMethod.MagicLink, mail.Sent[0].Method);
        Assert.Equal(ChallengeMethod.MagicLink, Assert.IsType<ResendResult.Accepted>(r).Ticket!.Method);
        Assert.DoesNotContain('+', mail.Sent[0].Secret);
        Assert.DoesNotContain('/', mail.Sent[0].Secret);
        Assert.Equal(43, mail.Sent[0].Secret.Length);
    }

    [Fact]
    public async Task ResendAsync_Code_MailsSixDigitsAndKeepsTheAttemptId()
    {
        var mail = new FakeEmailSender();
        var c = new FakeChallenges();

        ResendResult r = await Build(new FakeUsers { IdByEmail = UserId }, c, mail)
            .ResendAsync("user@example.com", default);

        Assert.Equal(ChallengeMethod.Otp, c.LastMethod);
        Assert.Matches("^[0-9]{6}$", mail.Sent[0].Secret);
        Assert.Equal(c.LastIssuedId, Assert.IsType<ResendResult.Accepted>(r).Ticket!.AttemptId);
    }

    [Fact]
    public async Task ResendAsync_UnknownAccount_IsNeverThrottled()
    {
        ResendResult unknown = await Build(new FakeUsers { IdByEmail = UserId, Pending = false },
                new FakeChallenges { IssueResult = CodeIssue.Throttled })
            .ResendAsync("ghost@example.com", default);

        Assert.Null(Assert.IsType<ResendResult.Accepted>(unknown).Ticket);
    }

    [Fact]
    public async Task ResendAsync_Throttled_DoesNotSayWhetherMailWentOut()
    {
        var mail = new FakeEmailSender();

        ResendResult r = await Build(new FakeUsers { IdByEmail = UserId },
                new FakeChallenges { IssueResult = CodeIssue.Throttled }, mail)
            .ResendAsync("user@example.com", default);

        Assert.IsType<ResendResult.Throttled>(r);
        Assert.Empty(mail.Sent);
    }

    [Fact]
    public async Task ResendAsync_BlankEmail_IsInvalidRequest_WithoutAnyIo()
    {
        var u = new FakeUsers { IdByEmail = UserId };
        ResendResult r = await Build(u, new FakeChallenges()).ResendAsync("   ", default);

        Assert.IsType<ResendResult.InvalidRequest>(r);
        Assert.False(u.FindCalled);
    }
}

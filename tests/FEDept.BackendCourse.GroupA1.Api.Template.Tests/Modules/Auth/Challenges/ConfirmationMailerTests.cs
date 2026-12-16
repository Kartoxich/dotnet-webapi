using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Challenges;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Challenges;

public class ConfirmationMailerTests
{
    private static readonly ConfirmationMessage Message = new(
        "user@example.com",
        ConfirmationPurpose.Login,
        ChallengeMethod.Otp,
        "123456",
        TimeSpan.FromMinutes(10),
        new ConfirmationTicket(
            ChallengeMethod.Otp, Guid.NewGuid(), DateTimeOffset.UtcNow, TimeSpan.FromMinutes(10), TimeSpan.FromSeconds(60)));

    [Fact]
    public async Task TrySendAsync_Accepted_ReturnsTrueAndHandsTheMessageOver()
    {
        var sender = new FakeEmailSender();

        bool sent = await TestMailer.Create(sender).TrySendAsync(Guid.NewGuid(), Message, default);

        Assert.True(sent);
        Assert.Same(Message, Assert.Single(sender.Sent));
    }

    [Fact]
    public async Task TrySendAsync_MailServerFails_ReturnsFalseInsteadOfThrowing()
    {
        bool sent = await TestMailer.Create(new BrokenEmailSender())
            .TrySendAsync(Guid.NewGuid(), Message, default);

        Assert.False(sent);
    }

    [Fact]
    public async Task TrySendAsync_Cancellation_IsNotSwallowed()
    {
        var mailer = new ConfirmationMailer(new CancelledEmailSender(), new CapturingAudit());

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            mailer.TrySendAsync(Guid.NewGuid(), Message, default));
    }

    private sealed class CancelledEmailSender : IEmailSender
    {
        public Task SendConfirmationAsync(ConfirmationMessage message, CancellationToken ct) =>
            throw new OperationCanceledException();
    }

    [Fact]
    public async Task TrySendAsync_Accepted_LogsOnlyIdsMethodAndPurpose()
    {
        var audit = new CapturingAudit();
        Guid userId = Guid.NewGuid();

        await new ConfirmationMailer(new FakeEmailSender(), audit).TrySendAsync(userId, Message, default);

        var entry = Assert.Single(audit.Entries);
        Assert.Equal(AuthAuditEvents.ConfirmationSent, entry.Event);
        Assert.Equal(Microsoft.Extensions.Logging.LogLevel.Information, entry.Level);
        Assert.Equal(userId.ToString(), entry.Fields.UserId?.Value);
        Assert.Equal("otp", entry.Fields.Method);
        Assert.Equal(Message.Ticket.AttemptId, entry.Fields.AttemptId);
        Assert.Equal("Login", entry.Fields.Reason);
        Assert.Null(entry.Exception);
        AssertNoSecrets(audit);
    }

    [Fact]
    public async Task TrySendAsync_MailServerFails_LogsAnErrorWithTheExceptionAndNoSecrets()
    {
        var audit = new CapturingAudit();

        await new ConfirmationMailer(new BrokenEmailSender(), audit)
            .TrySendAsync(Guid.NewGuid(), Message, default);

        var entry = Assert.Single(audit.Entries);
        Assert.Equal(AuthAuditEvents.ConfirmationMailFailed, entry.Event);
        Assert.Equal(Microsoft.Extensions.Logging.LogLevel.Error, entry.Level);
        Assert.IsType<InvalidOperationException>(entry.Exception);
        Assert.Equal(Message.Ticket.AttemptId, entry.Fields.AttemptId);
        AssertNoSecrets(audit);
    }

    private static void AssertNoSecrets(CapturingAudit audit)
    {
        Assert.DoesNotContain(Message.Secret, audit.Text);
        Assert.DoesNotContain(Message.Email, audit.Text);
    }
}

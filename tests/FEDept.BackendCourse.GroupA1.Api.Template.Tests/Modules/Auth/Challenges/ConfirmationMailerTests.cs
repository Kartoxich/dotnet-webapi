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
        var mailer = new ConfirmationMailer(new CancelledEmailSender(), NullLogger<ConfirmationMailer>.Instance);

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            mailer.TrySendAsync(Guid.NewGuid(), Message, default));
    }

    private sealed class CancelledEmailSender : IEmailSender
    {
        public Task SendConfirmationAsync(ConfirmationMessage message, CancellationToken ct) =>
            throw new OperationCanceledException();
    }
}

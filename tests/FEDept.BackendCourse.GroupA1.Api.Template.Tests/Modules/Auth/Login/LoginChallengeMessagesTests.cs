using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Login;

public class LoginChallengeMessagesTests
{
    private static ConfirmationTicket Ticket(ChallengeMethod method) =>
        new(method, Guid.NewGuid(), DateTimeOffset.UtcNow.AddMinutes(10), TimeSpan.FromMinutes(10), TimeSpan.FromSeconds(60));

    [Fact]
    public void Otp_SendsTheSecretAsIs()
    {
        ConfirmationTicket ticket = Ticket(ChallengeMethod.Otp);

        ConfirmationMessage message = LoginChallengeMessages.Build("a@b.c", "123456", ticket);

        Assert.Equal("123456", message.Secret);
        Assert.Equal(ConfirmationPurpose.Login, message.Purpose);
        Assert.Equal(ChallengeMethod.Otp, message.Method);
        Assert.Equal("a@b.c", message.Email);
    }

    [Fact]
    public void MagicLink_PrefixesTheSecretWithTheAttemptId()
    {
        ConfirmationTicket ticket = Ticket(ChallengeMethod.MagicLink);

        ConfirmationMessage message = LoginChallengeMessages.Build("a@b.c", "s3cret", ticket);

        Assert.True(LoginToken.TryParse(message.Secret, out Guid id, out string secret));
        Assert.Equal(ticket.AttemptId, id);
        Assert.Equal("s3cret", secret);
        Assert.Equal(ticket.Ttl, message.Ttl);
    }
}

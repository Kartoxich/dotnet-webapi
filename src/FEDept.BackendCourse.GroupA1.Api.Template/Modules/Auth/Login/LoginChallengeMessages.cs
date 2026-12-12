using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;

public static class LoginChallengeMessages
{
    public static ConfirmationMessage Build(string email, string secret, ConfirmationTicket ticket) => new(
        email,
        ConfirmationPurpose.Login,
        ticket.Method,
        ticket.Method == ChallengeMethod.MagicLink ? LoginToken.Format(ticket.AttemptId, secret) : secret,
        ticket.Ttl,
        ticket);
}

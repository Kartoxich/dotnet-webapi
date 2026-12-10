using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Email.Templates;

public sealed class LoginOtpEmailTemplate : IConfirmationEmailTemplate
{
    public ConfirmationPurpose Purpose => ConfirmationPurpose.Login;
    public ChallengeMethod Method => ChallengeMethod.Otp;

    public (string Subject, string Body) Render(string secret, TimeSpan ttl) => (
        "Your sign-in code",
        $"Your sign-in code is {secret}.\r\n\r\n" +
        $"It expires in {ttl.TotalMinutes:0} minutes.\r\n\r\n" +
        "If you did not try to sign in, ignore this email and consider changing your password.");
}

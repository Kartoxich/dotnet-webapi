using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Email.Templates;

public sealed class OtpEmailTemplate : IConfirmationEmailTemplate
{
    public ConfirmationPurpose Purpose => ConfirmationPurpose.Registration;
    public ChallengeMethod Method => ChallengeMethod.Otp;

    public (string Subject, string Body) Render(string secret, TimeSpan ttl) => (
        "Your confirmation code",
        $"Your confirmation code is {secret}.\r\n\r\n" +
        $"It expires in {ttl.TotalMinutes:0} minutes.\r\n\r\n" +
        "If you did not request this, ignore this email.");
}

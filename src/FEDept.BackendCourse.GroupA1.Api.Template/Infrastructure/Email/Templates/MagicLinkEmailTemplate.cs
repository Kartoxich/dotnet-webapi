using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using Microsoft.Extensions.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Email.Templates;

public sealed class MagicLinkEmailTemplate(IOptions<EmailOptions> emailOptions) : IConfirmationEmailTemplate
{
    private readonly EmailOptions _emailOptions = emailOptions.Value;

    public ConfirmationPurpose Purpose => ConfirmationPurpose.Registration;
    public ChallengeMethod Method => ChallengeMethod.MagicLink;

    public (string Subject, string Body) Render(string secret, TimeSpan ttl) => (
        "Confirm your email",
        $"Your confirmation token is {secret}.\r\n\r\n" +
        $"Open this page and enter it:\r\n" +
        $"{_emailOptions.ConfirmationLinkBaseUrl}\r\n\r\n" +
        $"It expires in {ttl.TotalMinutes:0} minutes.\r\n\r\n" +
        "If you did not request this, ignore this email.");
}

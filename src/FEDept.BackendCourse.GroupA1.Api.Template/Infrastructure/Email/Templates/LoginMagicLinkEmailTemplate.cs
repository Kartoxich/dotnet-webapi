using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using Microsoft.Extensions.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Email.Templates;

public sealed class LoginMagicLinkEmailTemplate(IOptions<EmailOptions> emailOptions) : IConfirmationEmailTemplate
{
    private readonly string _linkBase = emailOptions.Value.LoginConfirmationLinkBaseUrl;

    public ConfirmationPurpose Purpose => ConfirmationPurpose.Login;
    public ChallengeMethod Method => ChallengeMethod.MagicLink;

    public (string Subject, string Body) Render(string secret, TimeSpan ttl) => (
        "Confirm your sign-in",
        $"Open this link to finish signing in:\r\n" +
        $"{_linkBase}#token={secret}\r\n\r\n" +
        $"It expires in {ttl.TotalMinutes:0} minutes.\r\n\r\n" +
        "If you did not try to sign in, ignore this email and consider changing your password.");
}

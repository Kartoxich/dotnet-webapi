using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Email.Templates;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using Microsoft.Extensions.Options;
using Xunit;

public class LoginEmailTemplateTests
{
    private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(10);

    private static IOptions<EmailOptions> Email() => Options.Create(new EmailOptions
    {
        ConfirmationLinkBaseUrl = "http://localhost:5117/auth/register/confirm",
        LoginConfirmationLinkBaseUrl = "http://localhost:4200/login/confirm",
    });

    [Fact]
    public void Otp_IsForLoginAndOtp()
    {
        var t = new LoginOtpEmailTemplate();
        Assert.Equal(ConfirmationPurpose.Login, t.Purpose);
        Assert.Equal(ChallengeMethod.Otp, t.Method);
    }

    [Fact]
    public void Otp_BodyHasCodeAndLifetime_SubjectHasNoSecret()
    {
        (string subject, string body) = new LoginOtpEmailTemplate().Render("123456", Ttl);
        Assert.Contains("123456", body);
        Assert.Contains("10 minutes", body);
        Assert.DoesNotContain("123456", subject);
        Assert.Contains("sign-in", subject);
    }

    [Fact]
    public void MagicLink_IsForLoginAndMagicLink()
    {
        var t = new LoginMagicLinkEmailTemplate(Email());
        Assert.Equal(ConfirmationPurpose.Login, t.Purpose);
        Assert.Equal(ChallengeMethod.MagicLink, t.Method);
    }

    [Fact]
    public void MagicLink_PutsTheTokenInTheFragmentOfTheLoginPage()
    {
        string token = $"{Guid.NewGuid()}.abc_DEF-123";
        (string subject, string body) = new LoginMagicLinkEmailTemplate(Email()).Render(token, Ttl);

        Assert.Contains($"http://localhost:4200/login/confirm#token={token}", body);
        Assert.DoesNotContain("?token", body);
        Assert.DoesNotContain("register", body);
        Assert.DoesNotContain(token, subject);
    }

    [Fact]
    public void LoginTemplates_DoNotCollideWithRegistrationOnes()
    {
        IConfirmationEmailTemplate[] all =
        [
            new OtpEmailTemplate(), new MagicLinkEmailTemplate(Email()),
            new LoginOtpEmailTemplate(), new LoginMagicLinkEmailTemplate(Email()),
        ];
        // SmtpEmailSender builds a dictionary keyed by (purpose, method): a duplicate key would throw at startup.
        Assert.Equal(4, all.Select(t => (t.Purpose, t.Method)).Distinct().Count());
    }
}

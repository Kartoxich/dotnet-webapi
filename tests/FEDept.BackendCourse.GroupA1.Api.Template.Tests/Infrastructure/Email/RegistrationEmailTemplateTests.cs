using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Email.Templates;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using Microsoft.Extensions.Options;
using Xunit;

public class RegistrationEmailTemplateTests
{
    private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(15);

    private static IOptions<EmailOptions> Email() => Options.Create(new EmailOptions
    {
        ConfirmationLinkBaseUrl = "http://localhost:4200/register/confirm",
        LoginConfirmationLinkBaseUrl = "http://localhost:4200/login/confirm",
    });

    [Fact]
    public void Otp_IsForRegistrationAndOtp()
    {
        var t = new OtpEmailTemplate();
        Assert.Equal(ConfirmationPurpose.Registration, t.Purpose);
        Assert.Equal(ChallengeMethod.Otp, t.Method);
    }

    [Fact]
    public void Otp_BodyHasCodeAndLifetime_SubjectHasNoSecret()
    {
        (string subject, string body) = new OtpEmailTemplate().Render("654321", Ttl);

        Assert.Contains("654321", body);
        Assert.Contains("15 minutes", body);
        Assert.DoesNotContain("654321", subject);
    }

    [Fact]
    public void MagicLink_IsForRegistrationAndMagicLink()
    {
        var t = new MagicLinkEmailTemplate(Email());
        Assert.Equal(ConfirmationPurpose.Registration, t.Purpose);
        Assert.Equal(ChallengeMethod.MagicLink, t.Method);
    }

    [Fact]
    public void MagicLink_BodyHasTokenPageAndLifetime_SubjectHasNoSecret()
    {
        string token = $"{Guid.NewGuid()}.abc_DEF-123";

        (string subject, string body) = new MagicLinkEmailTemplate(Email()).Render(token, Ttl);

        Assert.Contains($"#token={token}", body);
        Assert.Contains("http://localhost:4200/register/confirm", body);
        Assert.DoesNotContain("/login/", body);
        Assert.Contains("15 minutes", body);
        Assert.DoesNotContain(token, subject);
    }
}

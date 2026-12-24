using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using Xunit;
using static FEDept.BackendCourse.GroupA1.Api.Template.Tests.Infrastructure.Configuration.OptionsTestConfig;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Infrastructure.Configuration;

public class SmtpOptionsTests
{
    [Fact]
    public void Valid_Binds() => Assert.Equal(1025, Bind<SmtpOptions>().Port);

    [Theory]
    [InlineData("Smtp:Host", null)]
    [InlineData("Smtp:Host", " ")]
    [InlineData("Smtp:Port", null)]
    [InlineData("Smtp:Port", "0")]
    [InlineData("Smtp:Port", "65536")]
    [InlineData("Smtp:From", null)]
    [InlineData("Smtp:From", "")]
    [InlineData("Smtp:From", "not-a-mailbox")]
    [InlineData("Smtp:From", "a b@corp.local")]
    [InlineData("Smtp:Security", "99")]
    public void BadValue_ThrowsAndNamesTheKey(string key, string? value) =>
        Assert.Contains(key, ErrorOf<SmtpOptions>((key, value)));

    [Fact]
    public void UnknownSecurityName_FailsAtBinding() =>
        Assert.Throws<InvalidOperationException>(() => Bind<SmtpOptions>(("Smtp:Security", "Bogus")));

    [Fact]
    public void FromWithDisplayName_IsAccepted() =>
        Assert.Contains("corp.local", Bind<SmtpOptions>(("Smtp:From", "Corp <noreply@corp.local>")).From);
}

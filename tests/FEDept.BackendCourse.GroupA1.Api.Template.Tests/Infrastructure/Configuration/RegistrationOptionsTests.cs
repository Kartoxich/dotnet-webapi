using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using Xunit;
using static FEDept.BackendCourse.GroupA1.Api.Template.Tests.Infrastructure.Configuration.OptionsTestConfig;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Infrastructure.Configuration;

public class RegistrationOptionsTests
{
    [Fact]
    public void Valid_Binds()
    {
        RegistrationOptions o = Bind<RegistrationOptions>();
        Assert.True(o.RequireConfirmation);
        Assert.Equal("otp", o.Method);
    }

    [Fact]
    public void MissingRequireConfirmation_Throws_NotSilentFalse() =>
        Assert.Contains("Registration:RequireConfirmation",
            ErrorOf<RegistrationOptions>(("Registration:RequireConfirmation", null)));

    [Fact]
    public void RequireConfirmationFalse_IsAccepted() =>
        Assert.False(Bind<RegistrationOptions>(("Registration:RequireConfirmation", "false")).RequireConfirmation);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("sms")]
    [InlineData("OTP")]
    public void BadMethod_Throws(string? method) =>
        Assert.Contains("Registration:Method", ErrorOf<RegistrationOptions>(("Registration:Method", method)));

    [Theory]
    [InlineData(null)]
    [InlineData("0")]
    [InlineData("-1")]
    public void NonPositivePerMinute_Throws(string? value) =>
        Assert.Contains("Registration:PerMinute", ErrorOf<RegistrationOptions>(("Registration:PerMinute", value)));
}

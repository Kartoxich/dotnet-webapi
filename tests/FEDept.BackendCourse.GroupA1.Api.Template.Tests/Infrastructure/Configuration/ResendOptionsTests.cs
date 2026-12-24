using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using Xunit;
using static FEDept.BackendCourse.GroupA1.Api.Template.Tests.Infrastructure.Configuration.OptionsTestConfig;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Infrastructure.Configuration;

public class ResendOptionsTests
{
    [Fact]
    public void Valid_Binds() => Assert.Equal(60, Bind<ResendOptions>().CooldownSeconds);

    [Theory]
    [InlineData("Resend:CooldownSeconds", null)]
    [InlineData("Resend:CooldownSeconds", "0")]
    [InlineData("Resend:PerMinute", null)]
    [InlineData("Resend:PerMinute", "0")]
    [InlineData("Resend:PerMinute", "-3")]
    public void BadValue_ThrowsAndNamesTheKey(string key, string? value) =>
        Assert.Contains(key, ErrorOf<ResendOptions>((key, value)));
}

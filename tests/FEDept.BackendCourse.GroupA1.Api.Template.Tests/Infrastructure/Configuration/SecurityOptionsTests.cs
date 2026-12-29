using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using Xunit;
using static FEDept.BackendCourse.GroupA1.Api.Template.Tests.Infrastructure.Configuration.OptionsTestConfig;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Infrastructure.Configuration;

public class SecurityOptionsTests
{
    [Theory]
    [InlineData("12")]
    [InlineData("13")]
    [InlineData("31")]
    public void InRange_Binds(string value) =>
        Assert.Equal(int.Parse(value), Bind<SecurityOptions>(("Security:WorkFactor", value)).WorkFactor);

    [Theory]
    [InlineData("11")]
    [InlineData("32")]
    [InlineData("0")]
    public void OutOfRange_Throws(string value) =>
        Assert.Contains("Security:WorkFactor", ErrorOf<SecurityOptions>(("Security:WorkFactor", value)));

    [Fact]
    public void Missing_UsesDefaultWorkFactor() =>
        Assert.Equal(12, Bind<SecurityOptions>(("Security:WorkFactor", null)).WorkFactor);
}

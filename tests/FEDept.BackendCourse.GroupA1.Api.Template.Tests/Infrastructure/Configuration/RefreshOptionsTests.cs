using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using Xunit;
using static FEDept.BackendCourse.GroupA1.Api.Template.Tests.Infrastructure.Configuration.OptionsTestConfig;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Infrastructure.Configuration;

public class RefreshOptionsTests
{
    [Fact]
    public void Bind_PositiveValue_Succeeds() => Assert.Equal(30, Bind<RefreshOptions>().PerMinute);

    [Theory]
    [InlineData(null)]
    [InlineData("0")]
    [InlineData("-1")]
    public void Bind_MissingOrNonPositive_ThrowsAndNamesTheKey(string? value) =>
        Assert.Contains("Refresh:PerMinute", ErrorOf<RefreshOptions>(("Refresh:PerMinute", value)));
}

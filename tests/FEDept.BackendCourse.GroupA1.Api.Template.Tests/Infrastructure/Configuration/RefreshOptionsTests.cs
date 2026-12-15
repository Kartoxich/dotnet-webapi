using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Infrastructure.Configuration;

public class RefreshOptionsTests
{
    private static RefreshOptions Bind(string? perMinute)
    {
        var values = new Dictionary<string, string?>();
        if (perMinute is not null)
        {
            values["Refresh:PerMinute"] = perMinute;
        }

        var services = new ServiceCollection();
        services.AddOptions<RefreshOptions>()
            .Bind(new ConfigurationBuilder().AddInMemoryCollection(values).Build()
                .GetSection(RefreshOptions.SectionName))
            .Validate(o => o.PerMinute > 0, $"{RefreshOptions.SectionName}:PerMinute must be positive.");

        return services.BuildServiceProvider().GetRequiredService<IOptions<RefreshOptions>>().Value;
    }

    [Fact]
    public void Bind_PositiveValue_Succeeds() => Assert.Equal(30, Bind("30").PerMinute);

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    public void Bind_NonPositive_Throws(string value) =>
        Assert.Throws<OptionsValidationException>(() => Bind(value));
}

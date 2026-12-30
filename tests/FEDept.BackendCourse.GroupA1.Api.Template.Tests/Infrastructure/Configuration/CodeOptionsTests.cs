using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;

public class CodeOptionsTests
{
    private static IConfiguration Config(int perMinute) =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Code:PerMinute"] = perMinute.ToString(),
            ["Code:Key"] = "test-key-0123456789abcdef-0123456789",
            ["Resend:PerMinute"] = "5",
        }).Build();

    private static CodeOptions Bind(IConfiguration config)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAppOptions(config);
        return services.BuildServiceProvider()
            .GetRequiredService<IOptions<CodeOptions>>().Value;
    }

    [Fact]
    public void Bind_PerMinuteAboveTheAttemptLimit_Succeeds()
        => Assert.Equal(6, Bind(Config(6)).PerMinute);

    [Theory]
    [InlineData(5)]
    [InlineData(4)]
    public void Bind_PerMinuteNotAboveTheAttemptLimit_ThrowsBecauseLockoutIsUnreachable(int perMinute)
    {
        OptionsValidationException ex = Assert.Throws<OptionsValidationException>(() => Bind(Config(perMinute)));
        Assert.Contains("unreachable", ex.Message);
    }

    [Fact]
    public void Bind_MissingCodeKey_ThrowsAndNamesTheKey()
    {
        IConfigurationRoot config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Code:PerMinute"] = "10", ["Resend:PerMinute"] = "5",
        }).Build();

        OptionsValidationException ex = Assert.Throws<OptionsValidationException>(() => Bind(config));
        Assert.Contains("Code:Key", ex.Message);
    }
}

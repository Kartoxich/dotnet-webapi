using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

public class EmailOptionsTests
{
    private static EmailOptions Bind(string? loginBase, string registrationBase = "http://localhost:5117/auth/register/confirm")
    {
        var values = new Dictionary<string, string?> { ["Email:ConfirmationLinkBaseUrl"] = registrationBase };
        if (loginBase is not null) values["Email:LoginConfirmationLinkBaseUrl"] = loginBase;

        IConfiguration config = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAppOptions(config);
        return services.BuildServiceProvider().GetRequiredService<IOptions<EmailOptions>>().Value;
    }

    [Fact]
    public void Bind_AbsoluteLoginLinkBase_Succeeds()
        => Assert.Equal("http://localhost:4200/login/confirm", Bind("http://localhost:4200/login/confirm").LoginConfirmationLinkBaseUrl);

    [Theory]
    [InlineData("/login/confirm")]
    [InlineData("not a url")]
    [InlineData("")]
    public void Bind_NonAbsoluteLoginLinkBase_ThrowsAndNamesTheKey(string value)
    {
        OptionsValidationException ex = Assert.Throws<OptionsValidationException>(() => Bind(value));
        Assert.Contains("Email:LoginConfirmationLinkBaseUrl", ex.Message);
    }

    [Fact]
    public void Bind_LoginLinkBaseWithFragment_Throws()
        => Assert.Throws<OptionsValidationException>(() => Bind("http://localhost:4200/login/confirm#x"));
}

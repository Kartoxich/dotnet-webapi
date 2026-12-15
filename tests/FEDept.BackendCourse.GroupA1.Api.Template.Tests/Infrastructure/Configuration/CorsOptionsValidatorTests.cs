using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.OptionsValidators;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Rules;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Rules;
using Microsoft.Extensions.Options;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Infrastructure.Configuration;

public class CorsOptionsValidatorTests
{
    private static CorsOptions Cors(string? origin = null, bool crossSite = false) =>
        new() { TrustedOrigin = origin, CrossSite = crossSite };

    private static ValidateOptionsResult Validate(CorsOptions o) =>
        new CorsOptionsValidator().Validate(null, o);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void NoOrigin_SameOriginMode_Succeeds(string? origin) =>
        Assert.True(Validate(Cors(origin)).Succeeded);

    [Theory]
    [InlineData("https://app.example.com")]
    [InlineData("http://localhost:4200")]
    public void GoodOrigin_Succeeds(string origin) =>
        Assert.True(Validate(Cors(origin)).Succeeded);

    [Theory]
    [InlineData("localhost:4200")]
    [InlineData("ftp://localhost")]
    [InlineData("http://localhost:4200/")]
    [InlineData("http://localhost:4200/app")]
    [InlineData("http://localhost:4200?x=1")]
    public void BadOrigin_Fails(string origin)
    {
        var result = Validate(Cors(origin));

        Assert.True(result.Failed);
        Assert.Contains(result.Failures!, f => f.Contains("Cors:TrustedOrigin"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void CrossSiteWithoutOrigin_Fails(string? origin)
    {
        var result = Validate(Cors(origin, crossSite: true));

        Assert.True(result.Failed);
        Assert.Contains(result.Failures!, f => f.Contains("Cors:CrossSite"));
    }

    [Fact]
    public void CrossSiteWithOrigin_Succeeds() =>
        Assert.True(Validate(Cors("https://app.example.com", crossSite: true)).Succeeded);

    [Fact]
    public void CrossSiteWithBadOrigin_ReportsOriginError() =>
        Assert.True(Validate(Cors("https://app.example.com/", crossSite: true)).Failed);

    [Fact]
    public void BadFormat_ReportsOneFailure()
    {
        var result = Validate(Cors("not-a-url"));

        Assert.Single(result.Failures!);
    }
}

public class OriginRulesTests
{
    [Theory]
    [InlineData("https://app.example.com", true)]
    [InlineData("http://localhost:3000", true)]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("localhost:3000", false)]
    [InlineData("ftp://localhost", false)]
    [InlineData("/path", false)]
    [InlineData("http://localhost:3000/", false)]
    [InlineData("http://localhost:3000/app", false)]
    [InlineData("http://localhost:3000#frag", false)]
    public void IsValidOrigin(string? value, bool expected) =>
        Assert.Equal(expected, OriginRules.IsValidOrigin(value));
}

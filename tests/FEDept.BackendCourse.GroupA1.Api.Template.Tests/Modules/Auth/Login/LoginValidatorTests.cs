using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Login;

public class LoginValidatorTests
{
    private const string Email = "user@example.com";

    [Fact]
    public void ValidBody_HasNoErrors() =>
        Assert.Empty(LoginValidator.Validate(Email, "secret"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-an-email")]
    public void BadEmail_ReportsEmailOnly(string? email)
    {
        var errors = LoginValidator.Validate(email, "secret");

        Assert.Equal(["email"], errors.Keys);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void MissingPassword_ReportsPasswordOnly(string? password)
    {
        var errors = LoginValidator.Validate(Email, password);

        Assert.Equal(["password"], errors.Keys);
    }

    [Fact]
    public void PasswordOf1024Chars_IsAccepted() =>
        Assert.Empty(LoginValidator.Validate(Email, new string('a', 1024)));

    [Fact]
    public void PasswordOf1025Chars_IsRejected() =>
        Assert.Equal(["password"], LoginValidator.Validate(Email, new string('a', 1025)).Keys);

    [Fact]
    public void ShortLegacyPassword_IsAccepted() =>
        Assert.Empty(LoginValidator.Validate(Email, "a"));

    [Fact]
    public void BothBad_ReportsBothFields()
    {
        var errors = LoginValidator.Validate(null, null);

        Assert.Equal(["email", "password"], errors.Keys.Order());
    }
}

using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Domain;

public class EmailNormalizerTests
{
    [Theory]
    [InlineData("")]
    [InlineData("\t")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Normalize_Whitespace(string? email)
        => Assert.Empty(EmailNormalizer.Normalize(email));

    [Fact]
    public void Normalize_ValidEmail()
    {
        const string email = " Test@Example.COM ";
        var normalizedEmail = EmailNormalizer.Normalize(email);

        Assert.Equal("test@example.com", normalizedEmail);
    }

    [Fact]
    public void Normalize_PreserveTag()
    {
        const string email = "User+Tag@X.CoM ";
        var normalizedEmail = EmailNormalizer.Normalize(email);

        Assert.Equal("user+tag@x.com", normalizedEmail);
    }

    [Theory]
    [InlineData("test@@@example.com")]
    [InlineData("test@@example.com")]
    [InlineData("@test@example.com")]
    [InlineData("test@example.com@")]
    public void Normalize_ExtraAtSigns_AreKeptSoValidationRejectsThem(string email)
        => Assert.Equal(email, EmailNormalizer.Normalize(email));
}

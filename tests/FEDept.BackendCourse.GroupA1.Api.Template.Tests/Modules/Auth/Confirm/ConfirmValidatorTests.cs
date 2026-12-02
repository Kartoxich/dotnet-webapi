using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Confirm;

public class ConfirmValidatorTests
{
    private static readonly Guid AttemptId = Guid.NewGuid();

    [Fact]
    public void Validate_WellFormedCodeRequest_ReturnsNoErrors()
    {
        var errors = ConfirmValidator.Validate(AttemptId, "123456", null);

        Assert.Empty(errors);
    }

    [Fact]
    public void Validate_MissingCodeAndAttemptId_ReportsBothFields()
    {
        var errors = ConfirmValidator.Validate(null, null, null);

        Assert.Contains("attemptId", errors.Keys);
        Assert.Contains("code", errors.Keys);
    }

    [Fact]
    public void Validate_EmptyAttemptId_IsRejected()
    {
        var errors = ConfirmValidator.Validate(Guid.Empty, "123456", null);

        Assert.Contains("attemptId", errors.Keys);
        Assert.DoesNotContain("code", errors.Keys);
    }

    [Fact]
    public void Validate_MalformedCode_IsRejected()
    {
        var errors = ConfirmValidator.Validate(AttemptId, "12ab56", null);

        Assert.Contains("code", errors.Keys);
        Assert.DoesNotContain("attemptId", errors.Keys);
    }

    [Fact]
    public void Validate_WellFormedToken_ReturnsNoErrors()
    {
        var errors = ConfirmValidator.Validate(null, null, "abc-def_123");

        Assert.Empty(errors);
    }

    [Fact]
    public void Validate_EmptyToken_IsRejected()
    {
        var errors = ConfirmValidator.Validate(null, null, "");

        Assert.Contains("token", errors.Keys);
    }

    [Fact]
    public void Validate_ValidTokenWithMalformedCode_IgnoresTheCode()
    {
        var errors = ConfirmValidator.Validate(Guid.Empty, "12ab56", "abc-def_123");

        Assert.Empty(errors);
    }

    [Fact]
    public void IsCodeRequest_WithAnAttemptIdAndNoToken_IsTrue()
    {
        Assert.True(ConfirmValidator.IsCodeRequest(AttemptId, null));
    }

    [Fact]
    public void IsCodeRequest_WithAToken_IsFalseEvenWhenTheAttemptIdIsPresent()
    {
        Assert.False(ConfirmValidator.IsCodeRequest(AttemptId, "abc-def_123"));
    }

    [Fact]
    public void IsCodeRequest_WithoutAUsableAttemptId_IsFalse()
    {
        Assert.False(ConfirmValidator.IsCodeRequest(null, null));
        Assert.False(ConfirmValidator.IsCodeRequest(Guid.Empty, null));
    }
}

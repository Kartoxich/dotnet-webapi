using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login.Confirm;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Login.Confirm;

public class LoginConfirmValidatorTests
{
    private static readonly Guid AttemptId = Guid.NewGuid();

    private static string Secret(byte[]? bytes = null) =>
        ConfirmationToken.Encode(bytes ?? new byte[ConfirmationToken.ByteCount]);

    private static bool Validate(
        LoginConfirmRequest request, out LoginConfirmInput? input, out IReadOnlyDictionary<string, string[]> errors) =>
        LoginConfirmValidator.TryValidate(request, out input, out errors);

    [Fact]
    public void AttemptIdWithSixDigitCode_IsAnOtpInput()
    {
        bool ok = Validate(new LoginConfirmRequest(AttemptId, "123456", null), out var input, out var errors);

        Assert.True(ok);
        Assert.Empty(errors);
        var otp = Assert.IsType<LoginConfirmInput.Otp>(input);
        Assert.Equal(AttemptId, otp.AttemptId);
        Assert.Equal("123456", otp.Code);
        Assert.Equal(ChallengeMethod.Otp, otp.Method);
    }

    [Fact]
    public void MagicLinkToken_IsResolvedToAttemptIdAndDecodedSecret()
    {
        byte[] bytes = ConfirmationToken.New();
        string token = LoginToken.Format(AttemptId, Secret(bytes));

        bool ok = Validate(new LoginConfirmRequest(null, null, token), out var input, out _);

        Assert.True(ok);
        var link = Assert.IsType<LoginConfirmInput.MagicLink>(input);
        Assert.Equal(AttemptId, link.AttemptId);
        Assert.Equal(bytes, link.Secret);
        Assert.Equal(ChallengeMethod.MagicLink, link.Method);
    }

    [Theory]
    [InlineData(null, null, new[] { "attemptId", "code" })]
    [InlineData("00000000-0000-0000-0000-000000000000", "123456", new[] { "attemptId" })]
    [InlineData("11111111-1111-1111-1111-111111111111", null, new[] { "code" })]
    [InlineData("11111111-1111-1111-1111-111111111111", "12345", new[] { "code" })]
    [InlineData("11111111-1111-1111-1111-111111111111", "12345a", new[] { "code" })]
    [InlineData("11111111-1111-1111-1111-111111111111", "1234567", new[] { "code" })]
    public void BadOtpFields_ReportOnlyTheBadFields(string? attemptId, string? code, string[] fields)
    {
        Guid? id = attemptId is null ? null : Guid.Parse(attemptId);

        bool ok = Validate(new LoginConfirmRequest(id, code, null), out var input, out var errors);

        Assert.False(ok);
        Assert.Null(input);
        Assert.Equal(fields.Order(), errors.Keys.Order());
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("not-a-guid.AAAA")]
    [InlineData("00000000-0000-0000-0000-000000000000.AAAA")]
    [InlineData("11111111-1111-1111-1111-111111111111.")]
    [InlineData("11111111-1111-1111-1111-111111111111.!!!!")]
    [InlineData("11111111-1111-1111-1111-111111111111.AAAA")] // decodes, but not 32 bytes
    public void MalformedToken_IsOneGenericTokenError(string token)
    {
        bool ok = Validate(new LoginConfirmRequest(null, null, token), out var input, out var errors);

        Assert.False(ok);
        Assert.Null(input);
        Assert.Equal(["token"], errors.Keys);
        Assert.Equal("Token is invalid", Assert.Single(errors["token"]));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void TokenTogetherWithOtpFields_IsRejectedEvenWhenBothAreValid(bool withAttemptId, bool withCode)
    {
        string token = LoginToken.Format(AttemptId, Secret());
        var request = new LoginConfirmRequest(withAttemptId ? AttemptId : null, withCode ? "123456" : null, token);

        bool ok = Validate(request, out var input, out var errors);

        Assert.False(ok);
        Assert.Null(input);
        Assert.Equal(["token"], errors.Keys);
    }

    [Fact]
    public void ErrorsNeverEchoTheSubmittedSecret()
    {
        const string secretToken = "11111111-1111-1111-1111-111111111111.s3cr3t-value";

        Validate(new LoginConfirmRequest(null, null, secretToken), out _, out var errors);

        Assert.DoesNotContain("s3cr3t-value", string.Concat(errors.Values.SelectMany(v => v)));
    }
}

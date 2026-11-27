using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth;

public class ConfirmationTokenTests
{
    [Fact]
    public void New_ReturnsThirtyTwoBytes()
    {
        Assert.Equal(32, ConfirmationToken.New().Length);
    }

    [Fact]
    public void Encode_IsUrlSafe()
    {
        for (var i = 0; i < 50; i++)
        {
            var encoded = ConfirmationToken.Encode(ConfirmationToken.New());

            Assert.DoesNotContain('+', encoded);
            Assert.DoesNotContain('/', encoded);
            Assert.DoesNotContain('=', encoded);
        }
    }

    [Fact]
    public void EncodeThenDecode_RoundTrips()
    {
        byte[] token = ConfirmationToken.New();

        Assert.Equal(token, ConfirmationToken.Decode(ConfirmationToken.Encode(token)));
    }

    [Fact]
    public void Decode_NullOrEmpty_IsNull()
    {
        Assert.Null(ConfirmationToken.Decode(null));
        Assert.Null(ConfirmationToken.Decode(""));
    }

    [Fact]
    public void Decode_NotBase64_IsNull()
    {
        Assert.Null(ConfirmationToken.Decode("not a token!"));
    }

    [Fact]
    public void Decode_DoesNotInventBytes()
    {
        byte[] token = ConfirmationToken.New();
        var encoded = ConfirmationToken.Encode(token);

        Assert.Equal(ConfirmationToken.ByteCount, ConfirmationToken.Decode(encoded)!.Length);
        Assert.NotEqual(token, ConfirmationToken.Decode(ConfirmationToken.Encode(new byte[16])));
    }
}

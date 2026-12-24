using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using Xunit;
using static FEDept.BackendCourse.GroupA1.Api.Template.Tests.Infrastructure.Configuration.OptionsTestConfig;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Infrastructure.Configuration;

public class CodeKeyTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("31-bytes-31-bytes-31-bytes-31-")]
    public void WeakOrMissingKey_Throws(string? key) =>
        Assert.Contains("Code:Key", ErrorOf<CodeOptions>(("Code:Key", key)));

    [Fact]
    public void Exactly32Bytes_Binds() =>
        Assert.Equal(32, Bind<CodeOptions>(("Code:Key", new string('k', 32))).KeyBytes.Length);

    [Fact]
    public void MultiByteKey_CountsBytesNotChars() =>
        // 16 two-byte chars = 32 bytes, only 16 chars
        Assert.Equal(32, Bind<CodeOptions>(("Code:Key", new string('é', 16))).KeyBytes.Length);
}

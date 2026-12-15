using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Security;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;
using Microsoft.Extensions.Options;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Infrastructure.Security;

public class DummyPasswordHashTests
{
    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    public void Dummy_UsesTheSameWorkFactorAsRealHashes(int workFactor)
    {
        var hasher = new BCryptPasswordHasher(Options.Create(new SecurityOptions { WorkFactor = workFactor }));

        string real = hasher.Hash("password");
        string dummy = new DummyPasswordHash(hasher).Value;

        Assert.Equal(Cost(real), Cost(dummy));
        Assert.Equal(workFactor, Cost(dummy));
    }

    [Fact]
    public void Dummy_NeverMatchesACommonPassword()
    {
        var hasher = new BCryptPasswordHasher(Options.Create(new SecurityOptions { WorkFactor = 4 }));

        string dummy = new DummyPasswordHash(hasher).Value;

        Assert.False(hasher.Verify("password", dummy));
    }

    private static int Cost(string bcryptHash) => int.Parse(bcryptHash.Split('$')[2]);
}

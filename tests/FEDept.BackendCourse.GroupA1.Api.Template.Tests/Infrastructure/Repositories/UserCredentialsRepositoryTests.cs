using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Persistence;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Infrastructure.Repositories;

public class UserCredentialsRepositoryTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task FindByEmail_KnownEmail_ReturnsIdHashAndStatus()
    {
        string email = NewEmail();
        User user = await SeedAsync(email, "hash-1", requireConfirmation: false);

        LoginUser? found = await FindAsync(email);

        Assert.NotNull(found);
        Assert.Equal(user.Id, found.Id);
        Assert.Equal("hash-1", found.PasswordHash);
        Assert.Equal(UserStatus.Active, found.Status);
    }

    [Fact]
    public async Task FindByEmail_UnknownEmail_ReturnsNull()
    {
        LoginUser? found = await FindAsync(NewEmail());

        Assert.Null(found);
    }

    [Fact]
    public async Task FindByEmail_PendingUser_IsStillReturnedWithPendingStatus()
    {
        string email = NewEmail();
        await SeedAsync(email, "hash-2", requireConfirmation: true);

        LoginUser? found = await FindAsync(email);

        Assert.NotNull(found);
        Assert.Equal(UserStatus.Pending, found.Status);
    }

    [Fact]
    public async Task FindByEmail_OnlyMatchesTheExactEmail()
    {
        string email = NewEmail();
        await SeedAsync(email, "hash-3", requireConfirmation: false);

        LoginUser? found = await FindAsync("other-" + email);

        Assert.Null(found);
    }

    private static string NewEmail() => $"creds-{Guid.NewGuid():N}@example.com";

    private async Task<User> SeedAsync(string email, string hash, bool requireConfirmation)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        User user = User.Register(email, hash, requireConfirmation);
        db.Users.Add(user);
        await db.SaveChangesAsync();

        return user;
    }

    private async Task<LoginUser?> FindAsync(string email)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var repo = scope.ServiceProvider.GetRequiredService<IUserCredentialsRepository>();

        return await repo.FindByEmailAsync(email, CancellationToken.None);
    }
}

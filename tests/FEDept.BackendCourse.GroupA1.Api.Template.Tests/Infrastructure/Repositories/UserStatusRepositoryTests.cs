using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Persistence;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Infrastructure.Repositories;

public class UserStatusRepositoryTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task FindStatusById_ActiveUser_ReturnsActive()
    {
        User user = await SeedAsync(requireConfirmation: false);

        Assert.Equal(UserStatus.Active, await FindAsync(user.Id));
    }

    [Fact]
    public async Task FindStatusById_PendingUser_ReturnsPending()
    {
        User user = await SeedAsync(requireConfirmation: true);

        Assert.Equal(UserStatus.Pending, await FindAsync(user.Id));
    }

    [Fact]
    public async Task FindStatusById_UnknownId_ReturnsNull()
    {
        Assert.Null(await FindAsync(Guid.NewGuid()));
    }

    private async Task<User> SeedAsync(bool requireConfirmation)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        User user = User.Register($"status-{Guid.NewGuid():N}@example.com", "hash", requireConfirmation);
        db.Users.Add(user);
        await db.SaveChangesAsync();

        return user;
    }

    private async Task<UserStatus?> FindAsync(Guid id)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var repo = scope.ServiceProvider.GetRequiredService<IUserStatusRepository>();

        return await repo.FindStatusByIdAsync(id, CancellationToken.None);
    }
}

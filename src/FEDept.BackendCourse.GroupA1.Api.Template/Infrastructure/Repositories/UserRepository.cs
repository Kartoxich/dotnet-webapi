using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Persistence;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;
using Microsoft.EntityFrameworkCore;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Repositories;

public sealed class UserRepository(AppDbContext db)
    : IUserRegistrationRepository,
        IUserActivationRepository,
        IUserLookupRepository,
        IUserCredentialsRepository,
        IUserStatusRepository
{
    public Task<Guid> AddAsync(User user, CancellationToken ct)
    {
        db.Users.Add(user);

        return Task.FromResult(user.Id);
    }

    public async Task<Guid?> FindIdByEmailAsync(string email, CancellationToken ct)
    {
        Guid id = await db.Users.AsNoTracking()
            .Where(u => u.Email == email)
            .Select(u => u.Id)
            .FirstOrDefaultAsync(ct);

        return id == Guid.Empty ? null : id;
    }

    public async Task<ConfirmedUser?> TryMarkActiveAsync(
        Guid id, DateTimeOffset now, CancellationToken ct)
    {
        int rows = await db.Users
            .Where(u => u.Id == id && u.Status == UserStatus.Pending)
            .ExecuteUpdateAsync(s => s
                .SetProperty(u => u.Status, UserStatus.Active)
                .SetProperty(u => u.UpdatedAt, now), ct);

        if (rows == 0)
        {
            return null;
        }

        return await db.Users.AsNoTracking()
            .Where(u => u.Id == id)
            .Select(u => new ConfirmedUser(u.Id, u.Email))
            .SingleAsync(ct);
    }

    public async Task<Guid?> FindPendingIdByEmailAsync(string email, CancellationToken ct)
    {
        Guid id = await db.Users.AsNoTracking()
            .Where(u => u.Email == email && u.Status == UserStatus.Pending)
            .Select(u => u.Id)
            .FirstOrDefaultAsync(ct);

        return id == Guid.Empty ? null : id;
    }

    public async Task<LoginUser?> FindByEmailAsync(string email, CancellationToken ct)
    {
        LoginUser? loginUser = await db.Users.AsNoTracking()
            .Where(u => u.Email == email)
            .Select(u => new LoginUser(u.Id, u.PasswordHash, u.Status))
            .FirstOrDefaultAsync(ct);

        return loginUser;
    }

    public async Task<UserStatus?> FindStatusByIdAsync(Guid userId, CancellationToken ct) =>
        await db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => (UserStatus?)u.Status)
            .FirstOrDefaultAsync(ct);
}

using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Persistence;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;
using Microsoft.EntityFrameworkCore;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Repositories;

public sealed class UserRepository(AppDbContext db) : IUserRepository
{
    public Task<Guid> AddAsync(string email, string passwordHash, UserStatus status, CancellationToken ct)
    {
        var user = new User
        {
            Email = email,
            PasswordHash = passwordHash,
            Status = status
        };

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

    public async Task<ConfirmedUser?> TryMarkActiveAsync(Guid id, CancellationToken ct)
    {
        User? user = await db.Users.FirstOrDefaultAsync(
            x => x.Id == id && x.Status == UserStatus.Pending, ct);

        if (user is null)
        {
            return null;
        }

        user.Status = UserStatus.Active;
        return new ConfirmedUser(user.Id, user.Email);
    }

    public async Task<Guid?> FindPendingIdByEmailAsync(string email, CancellationToken ct)
    {
        Guid id = await db.Users.AsNoTracking()
            .Where(u => u.Email == email && u.Status == UserStatus.Pending)
            .Select(u => u.Id)
            .FirstOrDefaultAsync(ct);

        return id == Guid.Empty ? null : id;
    }
}

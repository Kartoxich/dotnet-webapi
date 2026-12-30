using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Persistence;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Repositories;

internal static class UserRowLock
{
    private sealed class UserRow
    {
        public Guid Id { get; init; }
        public string Email { get; init; } = "";
        public string Status { get; init; } = "";
    }

    public static async Task<LockedUser?> LockUserAsync(this AppDbContext db, Guid userId, CancellationToken ct)
    {
        UserRow? row = await db.Database
            .SqlQuery<UserRow>($"""
                SELECT id AS "Id", email AS "Email", status AS "Status"
                FROM users
                WHERE id = {userId}
                FOR UPDATE
                """)
            .SingleOrDefaultAsync(ct);

        return row is null
            ? null
            : new LockedUser(row.Id, row.Email, UserStatusExtensions.FromColumn(row.Status));
    }
}

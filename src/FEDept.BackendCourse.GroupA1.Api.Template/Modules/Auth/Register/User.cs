using System.ComponentModel.DataAnnotations;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;

public class User
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public string Email { get; set; } = null!;
    public string PasswordHash { get; set; } = null!;
    public UserStatus Status { get; set; } = UserStatus.Pending;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    [Timestamp]
    public byte[] RowVersion { get; set; }

    public bool IsActive => Status == UserStatus.Active;

    public static User Register(string email, string passwordHash, bool requireConfirmation) => new()
    {
        Email = email,
        PasswordHash = passwordHash,
        Status = requireConfirmation ? UserStatus.Pending : UserStatus.Active,
    };
}

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;

public enum UserStatus
{
    Pending,
    Active,
    Blocked,
    Deleting,
    Deleted
}

public static class UserStatusExtensions
{
    public static string ToColumn(this UserStatus status) => status switch
    {
        UserStatus.Pending => "pending",
        UserStatus.Active => "active",
        UserStatus.Blocked => "blocked",
        UserStatus.Deleting => "deleting",
        UserStatus.Deleted => "deleted",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null)
    };

    public static UserStatus FromColumn(string s) => s switch
    {
        "pending" => UserStatus.Pending,
        "active" => UserStatus.Active,
        "blocked" => UserStatus.Blocked,
        "deleting" => UserStatus.Deleting,
        "deleted" => UserStatus.Deleted,
        _ => throw new InvalidOperationException($"Unknown user status: {s}"),
    };
}

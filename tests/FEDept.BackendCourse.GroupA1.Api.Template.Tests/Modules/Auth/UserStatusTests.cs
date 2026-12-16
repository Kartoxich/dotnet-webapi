using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth;

public class UserStatusTests
{
    public static TheoryData<UserStatus, string> Columns => new()
    {
        { UserStatus.Pending, "pending" },
        { UserStatus.Active, "active" },
        { UserStatus.Blocked, "blocked" },
        { UserStatus.Deleting, "deleting" },
        { UserStatus.Deleted, "deleted" },
    };

    [Theory]
    [MemberData(nameof(Columns))]
    public void ToColumnAndFromColumn_RoundTripEveryStatus(UserStatus status, string column)
    {
        Assert.Equal(column, status.ToColumn());
        Assert.Equal(status, UserStatusExtensions.FromColumn(column));
    }

    [Fact]
    public void EveryEnumValueIsCovered() =>
        Assert.Equal(Enum.GetValues<UserStatus>().Length, Columns.Count);

    [Fact]
    public void UnknownColumnValue_Throws() =>
        Assert.Throws<InvalidOperationException>(() => UserStatusExtensions.FromColumn("archived"));

    [Fact]
    public void UndefinedEnumValue_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => ((UserStatus)99).ToColumn());
}

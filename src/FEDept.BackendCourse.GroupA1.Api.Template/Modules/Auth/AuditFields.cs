namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;

public sealed record AuditFields(
    AuditUserId? UserId = null,
    string? Method = null,
    Guid? AttemptId = null,
    string? Result = null,
    string? Reason = null)
{
    public static readonly AuditFields None = new();

    public static AuditFields InvalidFields(IEnumerable<string> names) =>
        new(Reason: $"invalid:{string.Join(",", names)}");
}

public readonly record struct AuditUserId(string Value)
{
    public static implicit operator AuditUserId(Guid id) => new(id.ToString());

    public override string ToString() => Value;
}

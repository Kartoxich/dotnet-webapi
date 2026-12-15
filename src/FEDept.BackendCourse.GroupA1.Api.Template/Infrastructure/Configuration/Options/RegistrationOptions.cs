namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;

public sealed class RegistrationOptions
{
    public required int PerMinute { get; init; }
    public required bool RequireConfirmation { get; init; }
    public required string Method { get; init; }
}

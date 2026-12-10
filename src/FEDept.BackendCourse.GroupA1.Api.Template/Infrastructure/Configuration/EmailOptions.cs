namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration;

public sealed class EmailOptions
{
    public required string ConfirmationLinkBaseUrl { get; init; }

    public required string LoginConfirmationLinkBaseUrl { get; init; }
}

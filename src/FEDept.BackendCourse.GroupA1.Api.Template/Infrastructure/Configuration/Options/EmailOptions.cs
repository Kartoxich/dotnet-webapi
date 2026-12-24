using System.ComponentModel.DataAnnotations;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;

public sealed class EmailOptions
{
    [Required(ErrorMessage = "Email:ConfirmationLinkBaseUrl is required")]
    public string ConfirmationLinkBaseUrl { get; init; } = string.Empty;

    [Required(ErrorMessage = "Email:LoginConfirmationLinkBaseUrl is required")]
    public string LoginConfirmationLinkBaseUrl { get; init; } = string.Empty;
}

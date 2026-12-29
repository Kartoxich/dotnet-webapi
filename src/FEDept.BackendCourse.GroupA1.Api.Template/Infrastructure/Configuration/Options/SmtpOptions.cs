using System.ComponentModel.DataAnnotations;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Attributes;
using MailKit.Security;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;

public sealed class SmtpOptions
{
    [Required(ErrorMessage = "Smtp:Host is required")]
    public string Host { get; init; } = string.Empty;

    [Mailbox(ErrorMessage = "Smtp:From must be a valid mailbox address")]
    public string From { get; init; } = string.Empty;

    [Range(1, 65535, ErrorMessage = "Smtp:Port must be a valid port")]
    public int Port { get; init; }

    public SecureSocketOptions Security { get; init; } = SecureSocketOptions.None;

    [Range(1, 120, ErrorMessage = "Smtp:TimeoutSeconds must be between 1 and 120")]
    public int TimeoutSeconds { get; init; } = 10;
}

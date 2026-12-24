using System.ComponentModel.DataAnnotations;
using MimeKit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Attributes;

/// <summary>The value must parse as a single mailbox with a domain, e.g. <c>noreply@corp.local</c>.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class MailboxAttribute : ValidationAttribute
{
    public override bool IsValid(object? value) =>
        value is string s && MailboxAddress.TryParse(s, out MailboxAddress? mailbox) && mailbox.Address.Contains('@');
}

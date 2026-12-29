using System.Globalization;
using System.Text;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Email.Templates;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using MailKit;
using MailKit.Net.Smtp;
using Microsoft.Extensions.Options;
using MimeKit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Email;

public sealed class SmtpEmailSender(
    IOptions<SmtpOptions> options,
    IEnumerable<IConfirmationEmailTemplate> templates) : IEmailSender
{
    private readonly SmtpOptions _options = options.Value;
    private readonly IReadOnlyDictionary<(ConfirmationPurpose, ChallengeMethod), IConfirmationEmailTemplate> _templates =
        templates.ToDictionary(t => (t.Purpose, t.Method));

    public async Task SendConfirmationAsync(ConfirmationMessage message, CancellationToken ct)
    {
        if (!_templates.TryGetValue((message.Purpose, message.Method), out var template))
            throw new ArgumentOutOfRangeException(nameof(message), "No template for purpose and method");

        var mail = new MimeMessage();
        mail.From.Add(MailboxAddress.Parse(_options.From));
        var (address, format) = Addressing(message.Email);
        mail.To.Add(new MailboxAddress("", address));

        (mail.Subject, var body) = template.Render(message.Secret, message.Ttl);
        mail.Body = new BodyBuilder { TextBody = body }.ToMessageBody();

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(TimeSpan.FromSeconds(_options.TimeoutSeconds));

        try
        {
            using var client = new SmtpClient();
            await client.ConnectAsync(_options.Host, _options.Port, _options.Security, limit.Token);
            await client.SendAsync(format, mail, limit.Token);
            await client.DisconnectAsync(true, limit.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new TimeoutException("The SMTP server did not answer in time");
        }
    }

    private static (string Address, FormatOptions Format) Addressing(string email)
    {
        var format = FormatOptions.Default.Clone();
        var at = email.LastIndexOf('@');
        if (Ascii.IsValid(email.AsSpan(0, at)))
        {
            return (email, format);
        }

        format.International = true;
        return ($"{email[..at]}@{new IdnMapping().GetUnicode(email[(at + 1)..])}", format);
    }
}

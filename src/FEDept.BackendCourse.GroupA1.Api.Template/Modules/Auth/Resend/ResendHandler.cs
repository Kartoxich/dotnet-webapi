using System.Diagnostics;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Challenges;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;
using Microsoft.Extensions.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Resend;

public sealed class ResendHandler(
    IUserLookupRepository users,
    IChallengeDelivery delivery,
    IUnitOfWork unitOfWork,
    IOptions<ResendOptions> resendOptions,
    IAuthAudit audit)
{
    private readonly ResendOptions _resendOptions = resendOptions.Value;

    public async Task<ResendResult> ResendAsync(string? email, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            audit.Write(LogLevel.Warning, AuthAuditEvents.ResendRejected, AuditFields.InvalidFields(["email"]));
            return new ResendResult.InvalidRequest(new Dictionary<string, string[]>
            {
                ["email"] = ["A value is required."],
            });
        }

        var normalized = EmailNormalizer.Normalize(email);

        Guid? userId = await users.FindPendingIdByEmailAsync(normalized, ct);
        if (userId is null)
        {
            audit.Write(LogLevel.Information, AuthAuditEvents.ResendRejected, new AuditFields(Reason: "no_pending_account"));
            return new ResendResult.Accepted(null);
        }

        TimeSpan cooldown = TimeSpan.FromSeconds(_resendOptions.CooldownSeconds);

        return await delivery.DeliverAsync(userId.Value, normalized, cooldown, ct) switch
        {
            ChallengeDeliveryResult.Sent sent => await AcceptedAsync(sent.Ticket, ct),

            ChallengeDeliveryResult.Throttled throttled => Throttled(userId.Value, throttled.RetryAfter),

            ChallengeDeliveryResult.MailFailed => new ResendResult.MailFailed(),

            _ => throw new UnreachableException(),
        };
    }

    private async Task<ResendResult> AcceptedAsync(ConfirmationTicket ticket, CancellationToken ct)
    {
        await unitOfWork.SaveChangesAsync(ct);

        audit.Write(LogLevel.Information, AuthAuditEvents.ResendSucceeded);
        return new ResendResult.Accepted(ticket);
    }

    private ResendResult Throttled(Guid userId, TimeSpan retryAfter)
    {
        audit.Write(LogLevel.Information, AuthAuditEvents.ResendThrottled, new AuditFields(UserId: userId));
        return new ResendResult.Throttled(retryAfter);
    }
}

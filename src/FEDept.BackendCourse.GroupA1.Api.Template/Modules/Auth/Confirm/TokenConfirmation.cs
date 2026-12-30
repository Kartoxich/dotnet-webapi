using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;
using Microsoft.Extensions.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

public sealed class TokenConfirmation(
    IRegistrationChallenges challenges,
    AttemptConfirmation attemptConfirmation,
    IOptions<CodeOptions> codeOptions,
    TimeProvider time,
    IAuthAudit audit) : IConfirmationStrategy
{
    private readonly CodeOptions _codeOptions = codeOptions.Value;

    public async Task<ConfirmResult> ConfirmAsync(ConfirmRequest request, CancellationToken ct)
    {
        if (request.Token is not { } token || ConfirmationToken.Decode(token) is not { } raw
            || raw.Length != ConfirmationToken.ByteCount)
        {
            return Reject("malformed_token");
        }

        byte[] hash = CodeProtector.ProtectBytes(raw, _codeOptions.KeyBytes);

        return await attemptConfirmation.ConfirmAsync(ChallengeMethod.MagicLink, async cancel =>
        {
            LockedRegistrationAttempt? locked = await challenges.LockMagicLinkAsync(hash, cancel);

            return locked is { Attempt.IsLive: true } && !locked.Attempt.IsExpired(time.GetUtcNow())
                ? new ConfirmCheck.Matched(locked)
                : new ConfirmCheck.Rejected(Reject("no_live_attempt"));
        }, ct);
    }

    private ConfirmResult Reject(string reason)
    {
        audit.Write(LogLevel.Warning, AuthAuditEvents.ConfirmRejected,
            new AuditFields(Method: ChallengeMethod.MagicLink.ToColumn(), Reason: reason));
        return new ConfirmResult.InvalidCode();
    }
}

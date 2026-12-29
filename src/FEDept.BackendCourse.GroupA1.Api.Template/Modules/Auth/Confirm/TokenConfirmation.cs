using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;
using Microsoft.Extensions.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

public sealed class TokenConfirmation(
    IChallengeAttempts challenges,
    IAttemptConfirmation attemptConfirmation,
    IOptions<CodeOptions> codeOptions,
    IAuthAudit audit) : IConfirmationStrategy
{
    private readonly CodeOptions _codeOptions = codeOptions.Value;

    public async Task<ConfirmResult> ConfirmAsync(ConfirmRequest request, CancellationToken ct)
    {
        if (request.Token is not { } token || ConfirmationToken.Decode(token) is not { } raw
            || raw.Length != ConfirmationToken.ByteCount)
        {
            audit.Write(LogLevel.Warning, AuthAuditEvents.ConfirmRejected, new AuditFields(Method: ChallengeMethod.MagicLink.ToColumn(), Reason: "malformed_token"));
            return new ConfirmResult.InvalidCode();
        }

        AttemptInfo? attempt = await challenges.FindLiveBySecretHashAsync(
            CodeProtector.ProtectBytes(raw, _codeOptions.KeyBytes), ct);

        if (attempt is null)
        {
            audit.Write(LogLevel.Warning, AuthAuditEvents.ConfirmRejected, new AuditFields(Method: ChallengeMethod.MagicLink.ToColumn(), Reason: "no_live_attempt"));
            return new ConfirmResult.InvalidCode();
        }

        return await attemptConfirmation.ConfirmAsync(attempt, ChallengeMethod.MagicLink, ct);
    }
}

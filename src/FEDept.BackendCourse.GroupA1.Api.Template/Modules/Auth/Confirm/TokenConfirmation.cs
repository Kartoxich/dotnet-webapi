using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;
using Microsoft.Extensions.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

public sealed class TokenConfirmation(
    IChallengeAttempts challenges,
    IAttemptConfirmation attemptConfirmation,
    IOptions<CodeOptions> codeOptions,
    ILogger<TokenConfirmation> logger) : IConfirmationStrategy
{
    private readonly CodeOptions _codeOptions = codeOptions.Value;

    public async Task<ConfirmResult> ConfirmAsync(ConfirmRequest request, CancellationToken ct)
    {
        if (request.Token is not { } token || ConfirmationToken.Decode(token) is not { } raw)
        {
            logger.LogWarning("{Event}: malformed token", AuthAuditEvents.ConfirmRejected);
            return new ConfirmResult.InvalidCode();
        }

        AttemptInfo? attempt = await challenges.FindLiveBySecretHashAsync(
            CodeProtector.ProtectBytes(raw, _codeOptions.KeyBytes), ct);

        if (attempt is null)
        {
            logger.LogWarning("{Event}: no live attempt for the token", AuthAuditEvents.ConfirmRejected);
            return new ConfirmResult.InvalidCode();
        }

        return await attemptConfirmation.ConfirmAsync(attempt, ct);
    }
}

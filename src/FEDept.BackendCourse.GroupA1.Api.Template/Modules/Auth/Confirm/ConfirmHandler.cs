using Microsoft.Extensions.DependencyInjection;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

public sealed class ConfirmHandler(
    [FromKeyedServices("otp")] IConfirmationStrategy byCode,
    [FromKeyedServices("magic_link")] IConfirmationStrategy byToken,
    ILogger<ConfirmHandler> logger)
{
    public async Task<ConfirmResult> ConfirmAsync(
        Guid? attemptId, string? code, string? token, CancellationToken ct)
    {
        IReadOnlyDictionary<string, string[]> errors = ConfirmValidator.Validate(attemptId, code, token);

        if (errors.Count > 0)
        {
            logger.LogWarning("{Event}: {Fields}", AuthAuditEvents.ConfirmRejected, string.Join(",", errors.Keys));
            return new ConfirmResult.InvalidRequest(errors);
        }

        var request = new ConfirmRequest(attemptId, code, token);

        IConfirmationStrategy strategy = ConfirmValidator.IsCodeRequest(attemptId, token)
            ? byCode
            : byToken;

        return await strategy.ConfirmAsync(request, ct);
    }
}

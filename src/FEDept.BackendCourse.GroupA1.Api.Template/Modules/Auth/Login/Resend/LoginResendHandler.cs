using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;
using Microsoft.Extensions.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login.Resend;

public sealed class LoginResendHandler(
    ILoginChallenges challenges,
    IUnitOfWork unitOfWork,
    IConfirmationMailer mailer,
    IOptions<LoginOptions> loginOptions,
    IOptions<CodeOptions> codeOptions,
    IOptions<ResendOptions> resendOptions,
    TimeProvider time,
    ILogger<LoginResendHandler> logger)
{
    private readonly byte[] _key = loginOptions.Value.KeyBytes;
    private readonly TimeSpan _ttl = TimeSpan.FromMinutes(codeOptions.Value.TtlMinutes);
    private readonly TimeSpan _cooldown = TimeSpan.FromSeconds(resendOptions.Value.CooldownSeconds);

    private sealed record Prepared(LoginResendResult? Early, Fresh? Fresh);

    private sealed record Fresh(Guid UserId, string Email, string Secret, ConfirmationTicket Ticket);

    public async Task<LoginResendResult> ResendAsync(LoginResendRequest request, CancellationToken ct)
    {
        var attemptIdError = AttemptIdValidator.Validate(request.AttemptId);
        if (attemptIdError is not null)
        {
            logger.LogWarning("{Event}: {Fields}", AuthAuditEvents.LoginResendRejected, "attemptId");
            return new LoginResendResult.InvalidRequest(
                new Dictionary<string, string[]> { ["attemptId"] = [attemptIdError] });
        }

        Prepared prepared;
        try
        {
            prepared = await unitOfWork.InTransactionAsync(
                token => PrepareAsync(request.AttemptId!.Value, token), ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            logger.LogError(e, "{Event}", AuthAuditEvents.LoginResendUnavailable);
            return new LoginResendResult.Unavailable();
        }

        if (prepared.Early is not null)
        {
            return prepared.Early;
        }

        Fresh fresh = prepared.Fresh!;
        ConfirmationMessage message = LoginChallengeMessages.Build(fresh.Email, fresh.Secret, fresh.Ticket);

        if (!await mailer.TrySendAsync(fresh.UserId, message, ct))
        {
            return new LoginResendResult.MailFailed(fresh.Ticket);
        }

        logger.LogInformation(
            "{Event}: {UserId} {AttemptId}",
            AuthAuditEvents.LoginResendSucceeded, fresh.UserId, fresh.Ticket.AttemptId);
        return new LoginResendResult.Accepted(fresh.Ticket);
    }

    private async Task<Prepared> PrepareAsync(Guid attemptId, CancellationToken ct)
    {
        LockedAttempt? locked = await challenges.LockAttemptAsync(attemptId, ct);
        if (locked is null)
        {
            return Early(Rejected("unknown_attempt", attemptId));
        }

        (LockedUser user, LoginChallenge attempt) = locked;
        DateTimeOffset now = time.GetUtcNow();

        if (!attempt.IsLive)
        {
            return Early(attempt.ConsumedReason == LoginChallengeConsumedReason.AttemptsExhausted
                ? new LoginResendResult.AttemptsExhausted()
                : Rejected("consumed", attempt.Id, user.Id));
        }

        if (user.Status != UserStatus.Active)
        {
            attempt.Consume(LoginChallengeConsumedReason.UserInactive, now);
            await unitOfWork.SaveChangesAsync(ct);
            return Early(Rejected("user_inactive", attempt.Id, user.Id));
        }

        TimeSpan left = attempt.PauseLeft(now, _cooldown);
        if (left > TimeSpan.Zero)
        {
            logger.LogInformation(
                "{Event}: {UserId} {AttemptId}", AuthAuditEvents.LoginResendThrottled, user.Id, attempt.Id);
            return Early(new LoginResendResult.Throttled(left));
        }

        (ChallengeIssuance issuance, string secret) = ConfirmationChallenge.New(attempt.Method, _key, _ttl, time);
        attempt.Replace(issuance.SecretHash, issuance.IssuedAt);
        await unitOfWork.SaveChangesAsync(ct);

        var ticket = new ConfirmationTicket(attempt.Method, attempt.Id, issuance.ExpiresAt, _ttl, _cooldown);
        return new Prepared(null, new Fresh(user.Id, user.Email, secret, ticket));
    }

    private static Prepared Early(LoginResendResult result) => new(result, null);

    private LoginResendResult Rejected(string reason, Guid attemptId, Guid? userId = null)
    {
        logger.LogWarning(
            "{Event}: {Reason} {UserId} {AttemptId}", AuthAuditEvents.LoginResendRejected, reason, userId, attemptId);
        return new LoginResendResult.InvalidAttempt();
    }
}

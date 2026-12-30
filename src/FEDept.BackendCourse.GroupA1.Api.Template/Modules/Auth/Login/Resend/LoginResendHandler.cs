using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Challenges;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;
using Microsoft.Extensions.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login.Resend;

public sealed class LoginResendHandler(
    ILoginChallenges challenges,
    IUnitOfWork unitOfWork,
    ConfirmationMailer mailer,
    IOptions<LoginOptions> loginOptions,
    TimeProvider time,
    IAuthAudit audit)
{
    private readonly byte[] _key = loginOptions.Value.KeyBytes;

    private sealed record Prepared(LoginResendResult? Early, Fresh? Fresh);

    private sealed record Fresh(Guid UserId, string Email, string Secret, ConfirmationTicket Ticket);

    public async Task<LoginResendResult> ResendAsync(LoginResendRequest request, CancellationToken ct)
    {
        var attemptIdError = AttemptIdValidator.Validate(request.AttemptId);
        if (attemptIdError is not null)
        {
            audit.Write(LogLevel.Warning, AuthAuditEvents.LoginResendRejected, AuditFields.InvalidFields(["attemptId"]));
            return new LoginResendResult.InvalidRequest(
                new Dictionary<string, string[]> { ["attemptId"] = [attemptIdError] });
        }

        Prepared prepared;
        Guid? knownUser = null;
        try
        {
            prepared = await unitOfWork.InTransactionAsync(async token =>
            {
                Guid attemptId = request.AttemptId!.Value;
                LockedAttempt? locked = await challenges.LockAttemptAsync(attemptId, token);
                if (locked is null)
                {
                    return Early(Rejected("unknown_attempt", attemptId));
                }

                knownUser = locked.User.Id;

                return await PrepareAsync(locked, token);
            }, ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            audit.Write(LogLevel.Error, AuthAuditEvents.LoginResendUnavailable, new AuditFields(
                UserId: knownUser is { } id ? id : default(AuditUserId?), AttemptId: request.AttemptId), e);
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

        audit.Write(
            LogLevel.Information, AuthAuditEvents.LoginResendSucceeded,
            new AuditFields(
                UserId: fresh.UserId, Method: fresh.Ticket.Method.ToColumn(), AttemptId: fresh.Ticket.AttemptId));
        return new LoginResendResult.Accepted(fresh.Ticket);
    }

    private async Task<Prepared> PrepareAsync(LockedAttempt locked, CancellationToken ct)
    {
        (LockedUser user, LoginChallenge attempt) = locked;
        DateTimeOffset now = time.GetUtcNow();

        if (!attempt.IsLive)
        {
            return Early(attempt.ConsumedReason == LoginChallengeConsumedReason.AttemptsExhausted
                ? Exhausted(user.Id, attempt)
                : Rejected("consumed", attempt.Id, user.Id, attempt.Method));
        }

        if (user.Status != UserStatus.Active)
        {
            attempt.Consume(LoginChallengeConsumedReason.UserInactive, now);
            await unitOfWork.SaveChangesAsync(ct);
            return Early(Rejected("user_inactive", attempt.Id, user.Id, attempt.Method));
        }

        TimeSpan left = attempt.PauseLeft(now, ChallengeRules.ResendCooldown);
        if (left > TimeSpan.Zero)
        {
            audit.Write(
                LogLevel.Information, AuthAuditEvents.LoginResendThrottled,
                new AuditFields(Method: attempt.Method.ToColumn(), UserId: user.Id, AttemptId: attempt.Id));
            return Early(new LoginResendResult.Throttled(left));
        }

        (ChallengeIssuance issuance, string secret) = ConfirmationChallenge.New(attempt.Method, _key, ChallengeRules.Lifetime, time);
        attempt.Replace(issuance.SecretHash, issuance.IssuedAt);
        await unitOfWork.SaveChangesAsync(ct);

        var ticket = new ConfirmationTicket(attempt.Method, attempt.Id, issuance.ExpiresAt,
            ChallengeRules.Lifetime, ChallengeRules.ResendCooldown);
        return new Prepared(null, new Fresh(user.Id, user.Email, secret, ticket));
    }

    private LoginResendResult Exhausted(Guid userId, LoginChallenge attempt)
    {
        audit.Write(
            LogLevel.Warning, AuthAuditEvents.LoginResendRejected,
            new AuditFields(
                UserId: userId, Method: attempt.Method.ToColumn(), AttemptId: attempt.Id,
                Reason: "attempts_exhausted"));

        return new LoginResendResult.AttemptsExhausted();
    }

    private static Prepared Early(LoginResendResult result) => new(result, null);

    private LoginResendResult Rejected(string reason, Guid attemptId, Guid? userId = null, ChallengeMethod? method = null)
    {
        audit.Write(
            LogLevel.Warning, AuthAuditEvents.LoginResendRejected,
            new AuditFields(
                UserId: userId, Method: method?.ToColumn(), AttemptId: attemptId, Reason: reason));
        return new LoginResendResult.InvalidAttempt();
    }
}

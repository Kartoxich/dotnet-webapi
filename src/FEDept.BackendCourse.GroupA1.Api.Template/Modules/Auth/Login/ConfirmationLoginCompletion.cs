using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;
using Microsoft.Extensions.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;

public sealed class ConfirmationLoginCompletion(
    ILoginChallenges challenges,
    IUnitOfWork unitOfWork,
    IConfirmationMailer mailer,
    IOptions<LoginOptions> loginOptions,
    IOptions<CodeOptions> codeOptions,
    IOptions<ResendOptions> resendOptions,
    TimeProvider time,
    ILogger<ConfirmationLoginCompletion> logger) : ILoginCompletion
{
    private readonly LoginOptions _login = loginOptions.Value;
    private readonly TimeSpan _ttl = TimeSpan.FromMinutes(codeOptions.Value.TtlMinutes);
    private readonly TimeSpan _cooldown = TimeSpan.FromSeconds(resendOptions.Value.CooldownSeconds);

    private sealed record Started(LoginResult? Early, Issued? Issued);

    private sealed record Issued(string Email, ChallengeIssuance Issuance, string Secret);

    public async Task<LoginResult> CompleteAsync(Guid userId, CancellationToken ct)
    {
        Started started;
        try
        {
            // Cheap pre-check without a lock or a transaction: a repeated login inside the pause
            // costs one indexed read. It is racy on purpose; the locked re-check below is the real one.
            DateTimeOffset? lastSent = await challenges.FindLiveSentAtAsync(userId, ct);
            if (lastSent is { } sentAt)
            {
                TimeSpan left = LoginChallenge.PauseLeft(sentAt, time.GetUtcNow(), _cooldown);
                if (left > TimeSpan.Zero)
                {
                    return Throttled(userId, left);
                }
            }

            started = await unitOfWork.InTransactionAsync(token => StartAsync(userId, token), ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            logger.LogError(e, "{Event}", AuthAuditEvents.LoginUnavailable);
            return new LoginResult.Unavailable();
        }

        if (started.Early is not null)
        {
            return started.Early;
        }

        Issued issued = started.Issued!;
        var ticket = new ConfirmationTicket(
            issued.Issuance.Method, issued.Issuance.Id, issued.Issuance.ExpiresAt, _ttl, _cooldown);

        logger.LogInformation(
            "{Event}: {UserId} {Method} {AttemptId}",
            AuthAuditEvents.LoginChallengeCreated, userId, ticket.Method.ToColumn(), ticket.AttemptId);

        ConfirmationMessage message = LoginChallengeMessages.Build(issued.Email, issued.Secret, ticket);

        return await mailer.TrySendAsync(userId, message, ct)
            ? new LoginResult.ConfirmationRequired(ticket)
            : new LoginResult.MailFailed(ticket);
    }

    private async Task<Started> StartAsync(Guid userId, CancellationToken ct)
    {
        LockedLogin? locked = await challenges.LockForLoginAsync(userId, ct);

        if (locked is null || locked.User.Status != UserStatus.Active)
        {
            return new Started(new LoginResult.InvalidCredentials(), null);
        }

        DateTimeOffset now = time.GetUtcNow();

        if (locked.Live is { } live)
        {
            TimeSpan left = live.PauseLeft(now, _cooldown);
            if (left > TimeSpan.Zero)
            {
                return new Started(Throttled(userId, left), null);
            }

            live.Consume(LoginChallengeConsumedReason.Replaced, now);

            await unitOfWork.SaveChangesAsync(ct);
        }

        ChallengeMethod method = ChallengeMethodExtensions.FromColumn(_login.EmailConfirmationMethod);
        (ChallengeIssuance issuance, string secret) =
            ConfirmationChallenge.New(method, _login.KeyBytes, _ttl, time);

        challenges.Add(LoginChallenge.Start(userId, issuance));
        await unitOfWork.SaveChangesAsync(ct);

        return new Started(null, new Issued(locked.User.Email, issuance, secret));
    }

    private LoginResult Throttled(Guid userId, TimeSpan left)
    {
        logger.LogInformation(
            "{Event}: {UserId} throttled for {Seconds}s",
            AuthAuditEvents.LoginThrottled, userId, (int)Math.Ceiling(left.TotalSeconds));
        return new LoginResult.Throttled(left);
    }
}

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
    IAuthAudit audit) : ILoginCompletion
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
            if (await PausedAsync(userId, time.GetUtcNow(), ct) is { } paused)
            {
                return paused;
            }

            started = await unitOfWork.InTransactionAsync(token => StartAsync(userId, token), ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            audit.Write(LogLevel.Error, AuthAuditEvents.LoginUnavailable, new AuditFields(UserId: userId), e);
            return new LoginResult.Unavailable();
        }

        if (started.Early is not null)
        {
            return started.Early;
        }

        Issued issued = started.Issued!;
        var ticket = new ConfirmationTicket(
            issued.Issuance.Method, issued.Issuance.Id, issued.Issuance.ExpiresAt, _ttl, _cooldown);

        audit.Write(
            LogLevel.Information, AuthAuditEvents.LoginChallengeCreated,
            new AuditFields(UserId: userId, Method: ticket.Method.ToColumn(), AttemptId: ticket.AttemptId));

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
            audit.Write(LogLevel.Warning, AuthAuditEvents.LoginFailed, new AuditFields(UserId: userId, Reason: "inactive"));
            return new Started(new LoginResult.InvalidCredentials(), null);
        }

        DateTimeOffset now = time.GetUtcNow();

        if (await PausedAsync(userId, now, ct) is { } paused)
        {
            return new Started(paused, null);
        }

        if (locked.Live is { } live)
        {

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

    private async Task<LoginResult?> PausedAsync(Guid userId, DateTimeOffset now, CancellationToken ct)
    {
        if (await challenges.FindPausingAsync(userId, ct) is not { } latest)
        {
            return null;
        }

        TimeSpan left = LoginChallenge.PauseLeft(latest.SentAt, now, _cooldown);
        return left > TimeSpan.Zero ? Throttled(userId, latest.Id, latest.Method, left) : null;
    }

    private LoginResult Throttled(Guid userId, Guid attemptId, ChallengeMethod method, TimeSpan left)
    {
        audit.Write(LogLevel.Information, AuthAuditEvents.LoginThrottled,
            new AuditFields(UserId: userId, Method: method.ToColumn(), AttemptId: attemptId));
        return new LoginResult.Throttled(left);
    }
}

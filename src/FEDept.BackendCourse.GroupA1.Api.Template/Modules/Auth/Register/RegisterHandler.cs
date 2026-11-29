using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;

public sealed class RegisterHandler(
    IUserRepository users,
    IChallengeRepository challenges,
    IPasswordHasher hasher,
    IEmailSender emailSender,
    IUnitOfWork unitOfWork,
    IOptions<CodeOptions> codeOptions,
    IOptions<ResendOptions> resendOptions,
    IOptions<RegistrationOptions> registrationOptions,
    ILogger<RegisterHandler> logger)
{
    private readonly CodeOptions _codeOptions = codeOptions.Value;
    private readonly ResendOptions _resendOptions = resendOptions.Value;
    private readonly RegistrationOptions _registrationOptions = registrationOptions.Value;

    public async Task<RegisterResult> RegisterAsync(string? email, string? password, CancellationToken ct)
    {
        var normalized = EmailNormalizer.Normalize(email);

        IReadOnlyDictionary<string, string[]> errors = RegisterValidator.Validate(normalized, password);

        if (errors.Count > 0)
        {
            logger.LogWarning("{Event}: {Fields}", AuthAuditEvents.RegisterRejected, string.Join(",", errors.Keys));
            return new RegisterResult.InvalidRequest(errors);
        }

        if (await users.FindIdByEmailAsync(normalized, ct) is not null)
        {
            logger.LogWarning("{Event}", AuthAuditEvents.RegisterEmailTaken);
            throw new EmailAlreadyTakenException();
        }

        UserStatus status = _registrationOptions.RequireConfirmation
            ? UserStatus.Pending
            : UserStatus.Active;

        Guid userId = await users.AddAsync(normalized, hasher.Hash(password!), status, ct);

        if (status == UserStatus.Active)
        {
            await SaveAsync(ct);
            logger.LogInformation("{Event}: {UserId}", AuthAuditEvents.RegisterSucceeded, userId);
            return new RegisterResult.Created(userId, normalized);
        }

        ChallengeMethod method = ConfirmationChallenge.FromConfig(_registrationOptions.Method);

        (ConfirmationMessage message, byte[] hash) = ConfirmationChallenge.New(
            normalized, userId, method, _codeOptions, _resendOptions);

        CodeIssue issued = await unitOfWork.InTransactionAsync(async token =>
        {
            await SaveAsync(token);
            CodeIssue result = await challenges.IssueAsync(
                userId, method, hash, message.ExpiresAt, TimeSpan.Zero, token);
            await SaveAsync(token);
            return result;
        }, ct);

        if (issued == CodeIssue.Throttled)
        {
            logger.LogWarning("{Event}", AuthAuditEvents.RegisterEmailTaken);
            throw new EmailAlreadyTakenException();
        }

        try
        {
            await emailSender.SendConfirmationAsync(message, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "{Event}: {UserId}", AuthAuditEvents.RegisterMailFailed, userId);
            return new RegisterResult.MailFailed(userId, normalized);
        }

        logger.LogInformation(
            "{Event}: {Method} to {UserId}",
            AuthAuditEvents.ConfirmationSent, method.ToColumn(), userId);
        logger.LogInformation("{Event}: {UserId}", AuthAuditEvents.RegisterSucceeded, userId);
        return new RegisterResult.Pending(userId, normalized, message.Ticket);
    }

    private async Task SaveAsync(CancellationToken ct)
    {
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pg &&
                                           pg.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            logger.LogWarning("{Event}", AuthAuditEvents.RegisterEmailTaken);
            throw new EmailAlreadyTakenException();
        }
    }
}

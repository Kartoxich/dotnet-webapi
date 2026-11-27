using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;
using Microsoft.Extensions.Options;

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

        if (RegisterValidator.Validate(normalized, password) is { } errors)
        {
            logger.LogWarning("{Event}: {Fields}", AuthAuditEvents.RegisterRejected, string.Join(",", errors.Keys));
            return RegisterResult.InvalidRequest(errors);
        }

        if (await users.FindIdByEmailAsync(normalized, ct) is not null)
        {
            logger.LogWarning("{Event}", AuthAuditEvents.RegisterEmailTaken);
            throw new EmailAlreadyTakenException(normalized);
        }

        UserStatus status = _registrationOptions.RequireConfirmation
            ? UserStatus.Pending
            : UserStatus.Active;

        Guid userId = await users.CreateAsync(normalized, hasher.Hash(password!), status, ct);

        if (status == UserStatus.Active)
        {
            await unitOfWork.SaveChangesAsync(ct);
            logger.LogInformation("{Event}: {UserId}", AuthAuditEvents.RegisterSucceeded, userId);
            return RegisterResult.Created(userId, normalized);
        }

        ChallengeMethod method = ConfirmationChallenge.FromConfig(_registrationOptions.Method);

        (ConfirmationMessage message, byte[] hash) = ConfirmationChallenge.New(
            normalized, userId, method, _codeOptions, _resendOptions);

        await challenges.IssueAsync(
            userId, method, hash, message.ExpiresAt, TimeSpan.Zero, ct);

        try
        {
            await emailSender.SendConfirmationAsync(message, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "{Event}: {UserId}", AuthAuditEvents.RegisterMailFailed, userId);
            return RegisterResult.MailFailed(userId, normalized);
        }

        await unitOfWork.SaveChangesAsync(ct);

        logger.LogInformation(
            "{Event}: {Method} to {UserId}",
            AuthAuditEvents.ConfirmationSent, method.ToColumn(), userId);
        logger.LogInformation("{Event}: {UserId}", AuthAuditEvents.RegisterSucceeded, userId);
        return RegisterResult.Pending(userId, normalized, message.Ticket);
    }
}

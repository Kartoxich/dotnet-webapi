using System.Diagnostics;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Persistence;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Challenges;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;
using Microsoft.Extensions.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;

public sealed class RegisterHandler(
    IUserRegistrationRepository users,
    IPendingRegistration pendingRegistration,
    IPasswordHasher hasher,
    IUnitOfWork unitOfWork,
    IOptions<RegistrationOptions> registrationOptions,
    ILogger<RegisterHandler> logger)
{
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

        await RejectKnownEmailAsync(normalized, ct);

        User user = User.Register(
            normalized, hasher.Hash(password!), _registrationOptions.RequireConfirmation);

        await users.AddAsync(user, ct);

        if (user.IsActive)
        {
            await unitOfWork.SaveOrThrowEmailTakenAsync(ct);
            logger.LogInformation("{Event}: {UserId}", AuthAuditEvents.RegisterSucceeded, user.Id);
            return new RegisterResult.Created(user.Id, normalized);
        }

        return await pendingRegistration.IssueAsync(user, ct) switch
        {
            ChallengeDeliveryResult.Sent sent => Pending(user.Id, sent.Ticket),

            ChallengeDeliveryResult.Throttled => throw EmailTaken(),

            ChallengeDeliveryResult.MailFailed => new RegisterResult.MailFailed(),

            _ => throw new UnreachableException(),
        };
    }

    private RegisterResult Pending(Guid userId, ConfirmationTicket ticket)
    {
        logger.LogInformation("{Event}: {UserId}", AuthAuditEvents.RegisterSucceeded, userId);
        return new RegisterResult.Pending(ticket);
    }

    private EmailAlreadyTakenException EmailTaken()
    {
        logger.LogWarning("{Event}", AuthAuditEvents.RegisterEmailTaken);
        return new EmailAlreadyTakenException();
    }

    private async Task RejectKnownEmailAsync(string email, CancellationToken ct)
    {
        if (await users.FindIdByEmailAsync(email, ct) is null)
        {
            return;
        }

        throw EmailTaken();
    }
}

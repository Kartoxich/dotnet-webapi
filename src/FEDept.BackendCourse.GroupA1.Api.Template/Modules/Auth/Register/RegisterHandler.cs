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
    IChallengeDelivery delivery,
    IPasswordHasher hasher,
    IUnitOfWork unitOfWork,
    IOptions<RegistrationOptions> registrationOptions,
    IAuthAudit audit)
{
    private readonly RegistrationOptions _registrationOptions = registrationOptions.Value;

    public async Task<RegisterResult> RegisterAsync(string? email, string? password, CancellationToken ct)
    {
        var normalized = EmailNormalizer.Normalize(email);

        IReadOnlyDictionary<string, string[]> errors = RegisterValidator.Validate(normalized, password);

        if (errors.Count > 0)
        {
            audit.Write(LogLevel.Warning, AuthAuditEvents.RegisterRejected, AuditFields.InvalidFields(errors.Keys));
            return new RegisterResult.InvalidRequest(errors);
        }

        if (await users.FindIdByEmailAsync(normalized, ct) is { } ownerId)
        {
            return EmailTaken(ownerId);
        }

        var user = User.Register(
            normalized, hasher.Hash(password!), _registrationOptions.RequireConfirmation!.Value);

        users.Add(user);

        // Two requests can both pass the email check; the unique index then rejects the second one.
        try
        {
            return user.IsActive ? await CreateAsync(user, ct) : await RequestConfirmationAsync(user, ct);
        }
        catch (EmailAlreadyTakenException)
        {
            return EmailTaken(await users.FindIdByEmailAsync(normalized, ct));
        }
    }

    private async Task<RegisterResult> CreateAsync(User user, CancellationToken ct)
    {
        await unitOfWork.SaveOrThrowEmailTakenAsync(ct);
        audit.Write(LogLevel.Information, AuthAuditEvents.RegisterSucceeded, new AuditFields(UserId: user.Id));
        return new RegisterResult.Created(user.Id, user.Email);
    }

    private async Task<RegisterResult> RequestConfirmationAsync(User user, CancellationToken ct) =>
        await delivery.DeliverAsync(
                user.Id, user.Email, TimeSpan.Zero, ct, unitOfWork.SaveOrThrowEmailTakenAsync) switch
        {
            ChallengeDeliveryResult.Sent sent => Pending(user.Id, sent.Ticket),

            ChallengeDeliveryResult.Throttled => EmailTaken(user.Id),

            ChallengeDeliveryResult.MailFailed => MailFailed(user.Id),

            _ => throw new UnreachableException(),
        };

    private RegisterResult Pending(Guid userId, ConfirmationTicket ticket)
    {
        audit.Write(LogLevel.Information, AuthAuditEvents.RegisterSucceeded, new AuditFields(UserId: userId));
        return new RegisterResult.Pending(ticket);
    }

    private RegisterResult MailFailed(Guid userId)
    {
        audit.Write(LogLevel.Warning, AuthAuditEvents.RegisterMailFailed, new AuditFields(UserId: userId));
        return new RegisterResult.MailFailed();
    }

    private RegisterResult EmailTaken(Guid? ownerId)
    {
        audit.Write(LogLevel.Warning, AuthAuditEvents.RegisterEmailTaken,
            new AuditFields(UserId: ownerId is { } id ? id : (AuditUserId?)null));
        return new RegisterResult.EmailTaken();
    }
}

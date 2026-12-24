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

        await RejectKnownEmailAsync(normalized, ct);

        var user = User.Register(
            normalized, hasher.Hash(password!), _registrationOptions.RequireConfirmation!.Value);

        await users.AddAsync(user, ct);

        if (user.IsActive)
        {
            await unitOfWork.SaveOrThrowEmailTakenAsync(ct);
            audit.Write(LogLevel.Information, AuthAuditEvents.RegisterSucceeded, new AuditFields(UserId: user.Id));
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
        audit.Write(LogLevel.Information, AuthAuditEvents.RegisterSucceeded, new AuditFields(UserId: userId));
        return new RegisterResult.Pending(ticket);
    }

    private EmailAlreadyTakenException EmailTaken()
    {
        audit.Write(LogLevel.Warning, AuthAuditEvents.RegisterEmailTaken);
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

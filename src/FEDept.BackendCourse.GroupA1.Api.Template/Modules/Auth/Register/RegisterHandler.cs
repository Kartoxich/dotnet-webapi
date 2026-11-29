using System.Diagnostics;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;

public sealed class RegisterHandler(
    IUserRegistrationRepository users,
    PendingRegistration pendingRegistration,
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
            await SaveAsync(ct);
            logger.LogInformation("{Event}: {UserId}", AuthAuditEvents.RegisterSucceeded, user.Id);
            return new RegisterResult.Created(user.Id, normalized);
        }

        switch (await pendingRegistration.IssueAsync(user, ct))
        {
            case PendingRegistrationResult.MailFailed:
                return new RegisterResult.MailFailed(user.Id, normalized);

            case PendingRegistrationResult.Issued issued:
                logger.LogInformation("{Event}: {UserId}", AuthAuditEvents.RegisterSucceeded, user.Id);
                return new RegisterResult.Pending(user.Id, normalized, issued.Ticket);

            default:
                throw new UnreachableException();
        }
    }

    private async Task RejectKnownEmailAsync(string email, CancellationToken ct)
    {
        if (await users.FindIdByEmailAsync(email, ct) is null)
        {
            return;
        }

        logger.LogWarning("{Event}", AuthAuditEvents.RegisterEmailTaken);
        throw new EmailAlreadyTakenException();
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

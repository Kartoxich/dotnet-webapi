using System.Diagnostics;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Challenges;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;

public sealed class PendingRegistration(
    ChallengeDelivery delivery,
    IUnitOfWork unitOfWork)
{
    public Task<PendingRegistrationResult> IssueAsync(User user, CancellationToken ct) =>
        unitOfWork.InTransactionAsync<PendingRegistrationResult>(async token =>
        {
            try
            {
                await unitOfWork.SaveChangesAsync(token);
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException pg &&
                                               pg.SqlState == PostgresErrorCodes.UniqueViolation)
            {
                throw new EmailAlreadyTakenException();
            }

            ChallengeDeliveryResult result = await delivery.DeliverAsync(
                user.Id, user.Email, TimeSpan.Zero, token);

            await unitOfWork.SaveChangesAsync(token);

            return result switch
            {
                ChallengeDeliveryResult.Sent sent => new PendingRegistrationResult.Issued(sent.Ticket),

                ChallengeDeliveryResult.Throttled throttled =>
                    new PendingRegistrationResult.Throttled(throttled.RetryAfter),

                ChallengeDeliveryResult.MailFailed =>
                    new PendingRegistrationResult.MailFailed(),

                _ => throw new UnreachableException(),
            };
        }, ct);
}

using System.Diagnostics;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Persistence;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Challenges;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;

public sealed class PendingRegistration(
    IChallengeDelivery delivery,
    IUnitOfWork unitOfWork) : IPendingRegistration
{
    public Task<ChallengeDeliveryResult> IssueAsync(User user, CancellationToken ct) =>
        unitOfWork.InTransactionAsync<ChallengeDeliveryResult>(async token =>
        {
            await unitOfWork.SaveOrThrowEmailTakenAsync(token);

            ChallengeDeliveryResult result = await delivery.DeliverAsync(
                user.Id, user.Email, TimeSpan.Zero, token);

            await unitOfWork.SaveChangesAsync(token);

            return result;
        }, ct);
}

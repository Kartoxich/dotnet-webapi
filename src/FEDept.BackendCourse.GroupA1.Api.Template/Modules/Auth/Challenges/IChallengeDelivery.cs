namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Challenges;

public interface IChallengeDelivery
{
    Task<ChallengeDeliveryResult> DeliverAsync(
        Guid userId, string email, TimeSpan cooldown, CancellationToken ct,
        Func<CancellationToken, Task>? beforeIssue = null);
}

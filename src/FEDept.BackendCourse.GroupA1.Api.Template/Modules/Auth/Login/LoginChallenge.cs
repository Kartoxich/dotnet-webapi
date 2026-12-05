using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;

public class LoginChallenge
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid UserId { get; set; }
    public required byte[] SecretHash { get; set; }
    public ChallengeMethod Method { get; set; } = ChallengeMethod.Otp;
    public int Attempts { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset LastSentAt { get; set; }
    public DateTimeOffset? ConsumedAt { get; set; }
    public LoginChallengeConsumedReason? ConsumedReason { get; set; }

    public uint Version { get; set; }
}

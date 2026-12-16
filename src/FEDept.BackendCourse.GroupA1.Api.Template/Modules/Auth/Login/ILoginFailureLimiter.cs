namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;

public interface ILoginFailureLimiter
{
    /// <summary>Time left until the pair may try again, or <c>null</c> when it is not blocked.</summary>
    TimeSpan? RetryAfter(string normalizedEmail, string clientIp);

    /// <summary>Counts one failed attempt.</summary>
    void RecordFailure(string normalizedEmail, string clientIp);
}

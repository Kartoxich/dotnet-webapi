namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;

public interface ILoginFailureLimiter
{
    /// <summary>
    /// Counts a check as failed before it runs, so parallel requests cannot pass the limit together.
    /// Returns the time left when the pair is blocked, otherwise <c>null</c>.
    /// </summary>
    TimeSpan? TryReserve(string normalizedEmail, string clientIp);

    /// <summary>Gives the reserved slot back: the check did not fail.</summary>
    void Release(string normalizedEmail, string clientIp);

    /// <summary>Remembers which account the counted pair belongs to, for the audit.</summary>
    void Identify(string normalizedEmail, string clientIp, Guid userId);

    Guid? KnownUser(string normalizedEmail, string clientIp);
}

using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Email.Templates;

public interface IConfirmationEmailTemplate
{
    ChallengeMethod Method { get; }
    (string Subject, string Body) Render(string secret, TimeSpan ttl);
}

using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

public sealed record ConfirmationMessage(
    string Email,
    ConfirmationPurpose Purpose,
    ChallengeMethod Method,
    string Secret,
    TimeSpan Ttl,
    ConfirmationTicket Ticket);

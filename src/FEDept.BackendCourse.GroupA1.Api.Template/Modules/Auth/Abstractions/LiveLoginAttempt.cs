using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;

public sealed record LiveLoginAttempt(Guid Id, ChallengeMethod Method, DateTimeOffset SentAt);

using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Challenges;
using Microsoft.Extensions.Logging.Abstractions;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth;

internal static class TestMailer
{
    public static ConfirmationMailer Create(IEmailSender sender) =>
        new(sender, NullLogger<ConfirmationMailer>.Instance);
}

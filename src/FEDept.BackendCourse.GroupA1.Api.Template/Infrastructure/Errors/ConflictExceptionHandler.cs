using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using Microsoft.AspNetCore.Diagnostics;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Errors;

public sealed class ConflictExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken ct)
    {
        if (exception is not EmailAlreadyTakenException) return false;

        await AuthProblem.Response(
                AuthErrorTypes.EmailTaken, "Email is already registered", StatusCodes.Status409Conflict)
            .ExecuteAsync(http);
        return true;
    }
}

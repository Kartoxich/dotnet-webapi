using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using Microsoft.AspNetCore.Diagnostics;
using Npgsql;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;

public sealed class DatabaseUnavailableExceptionHandler(IAuthAudit audit) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken ct)
    {
        if (!IsDatabaseOutage(exception))
        {
            return false;
        }

        audit.Write(LogLevel.Error, AuthAuditEvents.RequestUnavailable,
            new AuditFields(Reason: exception.GetType().Name));
        await AuthProblem.Response(
                AuthErrorTypes.ServiceUnavailable, "Service is unavailable", StatusCodes.Status503ServiceUnavailable)
            .ExecuteAsync(http);
        return true;
    }

    private static bool IsDatabaseOutage(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is NpgsqlException database)
            {
                return database is not PostgresException server
                    || server.IsTransient
                    || server.SqlState is PostgresErrorCodes.InvalidCatalogName or PostgresErrorCodes.UndefinedTable;
            }
        }

        return false;
    }
}

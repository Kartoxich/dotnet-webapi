using System.Runtime.CompilerServices;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests;

internal static class TestEnvironment
{
    [ModuleInitializer]
    internal static void SetAuthConfig()
    {
        Set("Code__Key", "test-code-key-0123456789abcdef-eeeee");
        Set("Jwt__AccessSecret", "test-access-secret-0123456789abcdef-aaaa");
        Set("Jwt__RefreshSecret", "test-refresh-secret-0123456789abcdef-bbb");
        Set("Jwt__Issuer", "test-issuer");
        Set("Jwt__Audience", "test-audience");
        Set("Login__ChallengeHmacKey", "test-challenge-key-0123456789abcdef-ccc");
        Set("Audit__UnknownUserKey", "test-audit-key-0123456789abcdef-dddd");
        Set("Login__EmailConfirmationEnabled", "false");
        Set("Login__EmailConfirmationMethod", "otp");
        UseSeparateDatabase();
    }

    // Tests write users, so they get their own database next to the configured one.
    private static void UseSeparateDatabase()
    {
        var configured = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json")
            .AddJsonFile("appsettings.Development.json", optional: true)
            .AddUserSecrets(typeof(Program).Assembly, optional: true)
            .AddEnvironmentVariables()
            .Build()
            .GetConnectionString("Default");

        var connection = new NpgsqlConnectionStringBuilder(configured);
        connection.Database += "_tests";
        Set("ConnectionStrings__Default", connection.ConnectionString);

        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connection.ConnectionString)
            .Options);
        db.Database.Migrate();
    }

    private static void Set(string key, string value) =>
        Environment.SetEnvironmentVariable(key, value);
}

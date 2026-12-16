using System.Runtime.CompilerServices;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests;

internal static class TestEnvironment
{
    [ModuleInitializer]
    internal static void SetAuthConfig()
    {
        Set("Jwt__AccessSecret", "test-access-secret-0123456789abcdef-aaaa");
        Set("Jwt__RefreshSecret", "test-refresh-secret-0123456789abcdef-bbb");
        Set("Jwt__Issuer", "test-issuer");
        Set("Jwt__Audience", "test-audience");
        Set("Login__ChallengeHmacKey", "test-challenge-key-0123456789abcdef-ccc");
        Set("Audit__UnknownUserKey", "test-audit-key-0123456789abcdef-dddd");
        Set("Login__EmailConfirmationEnabled", "false");
        Set("Login__EmailConfirmationMethod", "otp");
    }

    private static void Set(string key, string value) =>
        Environment.SetEnvironmentVariable(key, value);
}

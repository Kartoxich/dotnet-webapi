namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration;

public static class SpecificationSettingNames
{
    private static readonly Dictionary<string, string> Keys = new()
    {
        ["JWT_ACCESS_SECRET"] = "Jwt:AccessSecret",
        ["JWT_REFRESH_SECRET"] = "Jwt:RefreshSecret",
        ["JWT_ISSUER"] = "Jwt:Issuer",
        ["JWT_AUDIENCE"] = "Jwt:Audience",
        ["LOGIN_CHALLENGE_HMAC_KEY"] = "Login:ChallengeHmacKey",
        ["LOGIN_EMAIL_CONFIRMATION_ENABLED"] = "Login:EmailConfirmationEnabled",
        ["LOGIN_EMAIL_CONFIRMATION_METHOD"] = "Login:EmailConfirmationMethod",
    };

    public static void AddSpecificationSettingNames(this ConfigurationManager configuration)
    {
        var values = Keys
            .Where(pair => !string.IsNullOrEmpty(configuration[pair.Key]))
            .ToDictionary(pair => pair.Value, pair => configuration[pair.Key]);

        configuration.AddInMemoryCollection(values);
    }
}

using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Infrastructure.Configuration;

/// <summary>A fully valid configuration; tests override or remove single keys.</summary>
internal static class OptionsTestConfig
{
    public static Dictionary<string, string?> Valid() => new()
    {
        ["Registration:PerMinute"] = "5",
        ["Registration:RequireConfirmation"] = "true",
        ["Registration:Method"] = "otp",
        ["Login:ChallengeHmacKey"] = "hmac-0123456789abcdef-0123456789abcdef",
        ["Login:EmailConfirmationEnabled"] = "true",
        ["Login:EmailConfirmationMethod"] = "otp",
        ["Login:PerMinute"] = "30",
        ["Login:FailureLimit"] = "5",
        ["Login:FailureWindowMinutes"] = "15",
        ["Jwt:AccessSecret"] = "access-0123456789abcdef-0123456789abc",
        ["Jwt:RefreshSecret"] = "refresh-0123456789abcdef-0123456789ab",
        ["Jwt:Issuer"] = "iss",
        ["Jwt:Audience"] = "aud",
        ["Audit:UnknownUserKey"] = "audit-0123456789abcdef-0123456789abcd",
        ["Refresh:PerMinute"] = "30",
        ["Code:PerMinute"] = "10",
        ["Code:MaxAttempts"] = "5",
        ["Code:TtlMinutes"] = "10",
        ["Code:Key"] = "code-key-0123456789abcdef-0123456789",
        ["Resend:CooldownSeconds"] = "60",
        ["Resend:PerMinute"] = "1",
        ["Security:WorkFactor"] = "12",
        ["Email:ConfirmationLinkBaseUrl"] = "http://localhost:5117/auth/register/confirm",
        ["Email:LoginConfirmationLinkBaseUrl"] = "http://localhost:4200/login/confirm",
        ["Smtp:Host"] = "localhost",
        ["Smtp:Port"] = "1025",
        ["Smtp:From"] = "noreply@corp.local",
        ["Smtp:Security"] = "None",
        ["Cors:TrustedOrigin"] = "",
        ["Cors:CrossSite"] = "false",
    };

    /// <summary>Valid config with <paramref name="overrides"/> applied; a null value removes the key.</summary>
    public static IConfiguration Build(params (string Key, string? Value)[] overrides)
    {
        Dictionary<string, string?> values = Valid();
        foreach ((string key, string? value) in overrides)
        {
            if (value is null) values.Remove(key); else values[key] = value;
        }

        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }

    /// <summary>Reads <c>IOptions&lt;T&gt;.Value</c>, which runs the registered validation.</summary>
    public static T Bind<T>(params (string Key, string? Value)[] overrides) where T : class
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAppOptions(Build(overrides));
        return services.BuildServiceProvider().GetRequiredService<IOptions<T>>().Value;
    }

    public static string ErrorOf<T>(params (string Key, string? Value)[] overrides) where T : class =>
        Xunit.Assert.Throws<OptionsValidationException>(() => Bind<T>(overrides)).Message;

    /// <summary>Starts a host, which runs every ValidateOnStart check.</summary>
    public static Task StartHostAsync(params (string Key, string? Value)[] overrides)
    {
        IHost host = new HostBuilder()
            .ConfigureServices(s => s.AddLogging().AddAppOptions(Build(overrides)))
            .Build();
        return host.StartAsync();
    }
}

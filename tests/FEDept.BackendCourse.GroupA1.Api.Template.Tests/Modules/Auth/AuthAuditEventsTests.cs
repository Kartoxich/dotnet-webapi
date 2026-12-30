using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Challenges;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Csrf;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login.Resend;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Logout;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Refresh;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Resend;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Session;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth;

public class AuthAuditEventsTests
{
    private static readonly Type[] HandlerTypes =
        [typeof(RegisterHandler), typeof(ConfirmHandler), typeof(ResendHandler), typeof(LoginHandler), typeof(LoginConfirmHandler), typeof(LoginResendHandler), typeof(DirectLoginCompletion), typeof(ConfirmationMailer), typeof(RefreshHandler), typeof(LogoutHandler), typeof(SessionAuthenticationHandler), typeof(ChallengeDelivery), typeof(AuthRateLimiting), typeof(CsrfMiddleware)];

    private static string[] Values() =>
        typeof(AuthAuditEvents)
            .GetFields()
            .Select(f => (string)f.GetValue(null)!)
            .ToArray();

    [Fact]
    public void EveryEventIsNamespacedAndLowerSnakeCase()
    {
        Assert.NotEmpty(Values());

        foreach (var value in Values())
        {
            Assert.StartsWith("auth.", value);
            Assert.Matches(@"^[a-z][a-z0-9_]*(\.[a-z][a-z0-9_]*)+$", value);
        }
    }

    [Fact]
    public void EventNamesAreUnique()
    {
        Assert.Equal(Values().Length, Values().Distinct().Count());
    }

    [Fact]
    public void EveryEventIsUsedAtLeastOnce()
    {
        var sources = HandlerTypes.SelectMany(SourceFiles).Aggregate(string.Concat);

        foreach (var name in typeof(AuthAuditEvents).GetFields().Select(f => f.Name))
        {
            Assert.Contains($"AuthAuditEvents.{name}", sources);
        }
    }

    private static IEnumerable<string> SourceFiles(Type type)
    {
        // Namespace below Modules.Auth maps to folders: ...Auth.Login.Confirm -> Modules/Auth/Login/Confirm.
        const string authNamespace = "FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth";
        var relative = type.Namespace![authNamespace.Length..].Split('.', StringSplitOptions.RemoveEmptyEntries);

        var folder = Path.Combine(
            [RepositoryRoot(), "src", "FEDept.BackendCourse.GroupA1.Api.Template", "Modules", "Auth", .. relative]);

        return Directory.GetFiles(folder, "*.cs").Select(File.ReadAllText);
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null &&
               !File.Exists(Path.Combine(directory.FullName,
                   "FEDept.BackendCourse.GroupA1.Api.Template.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName
               ?? throw new InvalidOperationException("Solution root not found above the test output");
    }
}

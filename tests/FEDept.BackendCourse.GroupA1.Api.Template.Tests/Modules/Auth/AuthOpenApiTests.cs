using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth;

public class AuthOpenApiTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private async Task<JsonElement> DocumentAsync()
    {
        using var client = factory.CreateClient();

        var body = await client.GetStringAsync("/openapi/v1.json");

        return JsonDocument.Parse(body).RootElement;
    }

    private static JsonElement Path(JsonElement document, string path) =>
        document.GetProperty("paths").GetProperty(path).GetProperty("post");

    private static string[] Statuses(JsonElement operation) =>
        operation.GetProperty("responses").EnumerateObject()
            .Select(p => p.Name)
            .OrderBy(s => s)
            .ToArray();

    [Fact]
    public async Task Register_DocumentsEveryOutcomeTheContractAllows()
    {
        JsonElement operation = Path(await DocumentAsync(), "/auth/register");

        Assert.Equal(
            ["201", "202", "400", "403", "409", "415", "429", "503"],
            Statuses(operation));
    }

    [Fact]
    public async Task Confirm_DocumentsSuccessValidationAndLockout()
    {
        JsonElement operation = Path(await DocumentAsync(), "/auth/register/confirm");

        Assert.Equal(["200", "400", "403", "415", "429", "503"], Statuses(operation));
    }

    [Fact]
    public async Task Resend_DocumentsAcceptedThrottledAndMailFailure()
    {
        JsonElement operation = Path(await DocumentAsync(), "/auth/register/resend");

        Assert.Equal(["202", "400", "403", "415", "429", "503"], Statuses(operation));
    }

    [Fact]
    public async Task Login_DocumentsCookieSuccessNeutralFailureThrottleAndOutage()
    {
        JsonElement operation = Path(await DocumentAsync(), "/auth/login");

        Assert.Equal(["202", "204", "400", "401", "403", "415", "429", "503"], Statuses(operation));
    }

    [Fact]
    public async Task LoginConfirm_DocumentsCookieSuccessNeutralFailuresThrottleAndOutage()
    {
        JsonElement operation = Path(await DocumentAsync(), "/auth/login/confirm");

        Assert.Equal(["204", "400", "401", "403", "415", "429", "503"], Statuses(operation));
    }

    [Fact]
    public async Task LoginResend_DocumentsAcceptedThrottledAndMailFailure()
    {
        JsonElement operation = Path(await DocumentAsync(), "/auth/login/resend");

        Assert.Equal(["202", "400", "403", "415", "429", "503"], Statuses(operation));
    }

    [Fact]
    public async Task Refresh_DocumentsCookieSuccessNeutral401ThrottleAndOutage()
    {
        JsonElement operation = Path(await DocumentAsync(), "/auth/refresh");

        Assert.Equal(["204", "401", "403", "429", "503"], Statuses(operation));
    }

    [Fact]
    public async Task Logout_DocumentsNoContentAndCsrfRejection()
    {
        JsonElement operation = Path(await DocumentAsync(), "/auth/logout");

        Assert.Equal(["204", "403"], Statuses(operation));
    }

    [Fact]
    public async Task EveryOperationIsNamedAndTaggedForGrouping()
    {
        JsonElement document = await DocumentAsync();

        foreach (var path in new[]
                 { "/auth/register", "/auth/register/confirm", "/auth/register/resend", "/auth/login", "/auth/login/confirm", "/auth/login/resend", "/auth/refresh", "/auth/logout" })
        {
            JsonElement operation = Path(document, path);

            Assert.False(string.IsNullOrEmpty(operation.GetProperty("operationId").GetString()));
            Assert.Equal("auth", operation.GetProperty("tags")[0].GetString());
        }
    }

    [Fact]
    public async Task ProblemResponsesCarryAProblemDocumentSchema()
    {
        JsonElement operation = Path(await DocumentAsync(), "/auth/register");

        JsonElement media = operation.GetProperty("responses").GetProperty("409")
            .GetProperty("content").GetProperty("application/problem+json");

        Assert.Equal(
            "#/components/schemas/ProblemDocument",
            media.GetProperty("schema").GetProperty("$ref").GetString());
    }

    [Fact]
    public async Task ConfirmationBodiesNeverDescribeTheSecret()
    {
        JsonElement document = await DocumentAsync();
        var text = document.GetRawText();

        Assert.DoesNotContain("\"secret\"", text);
    }

    private static readonly string[] PostPaths =
    [
        "/auth/register", "/auth/register/confirm", "/auth/register/resend", "/auth/login",
        "/auth/login/confirm", "/auth/login/resend", "/auth/refresh", "/auth/logout",
    ];

    [Fact]
    public async Task EveryPost_Documents403WithAProblemDocumentAndTheCsrfHeader()
    {
        JsonElement document = await DocumentAsync();

        foreach (var path in PostPaths)
        {
            JsonElement operation = Path(document, path);

            JsonElement media = operation.GetProperty("responses").GetProperty("403")
                .GetProperty("content").GetProperty("application/problem+json");
            Assert.Equal(
                "#/components/schemas/ProblemDocument",
                media.GetProperty("schema").GetProperty("$ref").GetString());
            Assert.Contains(
                "urn:fedept:auth:csrf-rejected",
                operation.GetProperty("responses").GetProperty("403").GetProperty("description").GetString());

            var headers = operation.GetProperty("parameters").EnumerateArray()
                .Where(p => p.GetProperty("in").GetString() == "header")
                .Select(p => p.GetProperty("name").GetString())
                .ToArray();
            Assert.Single(headers, "X-CSRF-Protection");
        }
    }

    [Fact]
    public async Task Login429_NamesBothSources()
    {
        JsonElement operation = Path(await DocumentAsync(), "/auth/login");

        string description = operation.GetProperty("responses").GetProperty("429")
            .GetProperty("description").GetString()!;

        Assert.Contains("urn:fedept:auth:login-rate-limit", description);
        Assert.Contains("urn:fedept:auth:login-failure-limit", description);
        Assert.Contains("Retry-After", description);
    }

    [Fact]
    public async Task EverySchemaReferenceResolves()
    {
        JsonElement document = await DocumentAsync();
        JsonElement schemas = document.GetProperty("components").GetProperty("schemas");

        foreach (Match match in Regex.Matches(document.GetRawText(), "#/components/schemas/(\\w+)"))
        {
            Assert.True(schemas.TryGetProperty(match.Groups[1].Value, out _), match.Value);
        }
    }

    [Theory]
    [InlineData("/auth/login")]
    [InlineData("/auth/login/resend")]
    public async Task MailFailure503_DocumentsProblemAndTicketBodies(string path)
    {
        JsonElement content = Path(await DocumentAsync(), path)
            .GetProperty("responses").GetProperty("503").GetProperty("content");

        Assert.True(content.TryGetProperty("application/problem+json", out _));
        Assert.True(content.TryGetProperty("application/json", out _));
    }

    [Fact]
    public async Task NoGetEndpointDocumentsTheCsrfResponse()
    {
        JsonElement document = await DocumentAsync();

        foreach (var path in document.GetProperty("paths").EnumerateObject())
        {
            if (path.Value.TryGetProperty("get", out JsonElement get))
            {
                Assert.False(get.GetProperty("responses").TryGetProperty("403", out _), path.Name);
            }
        }
    }
}

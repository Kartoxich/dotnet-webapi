using System.Text.Json;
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
            ["201", "202", "400", "409", "429", "503"],
            Statuses(operation));
    }

    [Fact]
    public async Task Confirm_DocumentsSuccessValidationAndLockout()
    {
        JsonElement operation = Path(await DocumentAsync(), "/auth/register/confirm");

        Assert.Equal(["200", "400", "429"], Statuses(operation));
    }

    [Fact]
    public async Task Resend_DocumentsAcceptedThrottledAndMailFailure()
    {
        JsonElement operation = Path(await DocumentAsync(), "/auth/register/resend");

        Assert.Equal(["202", "400", "429", "503"], Statuses(operation));
    }

    [Fact]
    public async Task Login_DocumentsCookieSuccessNeutralFailureThrottleAndOutage()
    {
        JsonElement operation = Path(await DocumentAsync(), "/auth/login");

        Assert.Equal(["202", "204", "400", "401", "429", "503"], Statuses(operation));
    }

    [Fact]
    public async Task LoginConfirm_DocumentsCookieSuccessNeutralFailuresThrottleAndOutage()
    {
        JsonElement operation = Path(await DocumentAsync(), "/auth/login/confirm");

        Assert.Equal(["204", "400", "401", "429", "503"], Statuses(operation));
    }

    [Fact]
    public async Task LoginResend_DocumentsAcceptedThrottledAndMailFailure()
    {
        JsonElement operation = Path(await DocumentAsync(), "/auth/login/resend");

        Assert.Equal(["202", "400", "429", "503"], Statuses(operation));
    }

    [Fact]
    public async Task Refresh_DocumentsCookieSuccessNeutral401ThrottleAndOutage()
    {
        JsonElement operation = Path(await DocumentAsync(), "/auth/refresh");

        Assert.Equal(["204", "401", "429", "503"], Statuses(operation));
    }

    [Fact]
    public async Task Logout_DocumentsOnlyNoContent()
    {
        JsonElement operation = Path(await DocumentAsync(), "/auth/logout");

        Assert.Equal(["204"], Statuses(operation));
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
            .GetProperty("content").GetProperty("application/json");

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
}

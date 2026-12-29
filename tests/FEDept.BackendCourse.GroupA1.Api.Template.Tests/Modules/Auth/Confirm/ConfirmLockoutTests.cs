using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Confirm;

public class ConfirmLockoutTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client = factory
        .WithWebHostBuilder(builder => builder
            .ConfigureLogging(logging => logging.ClearProviders())
            .ConfigureTestServices(s => s.AddSingleton<IEmailSender, NoopEmailSender>()))
        .CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });

    [Fact]
    public async Task Confirm_FifthWrongCodeIs400_AndTheNextRequestIs429()
    {
        var registered = await _client.PostAsJsonAsync(
            "/auth/register",
            new { email = $"lockout-{Guid.NewGuid():N}@example.com", password = "secret12" });
        Assert.Equal(HttpStatusCode.Accepted, registered.StatusCode);

        var ticket = await registered.Content.ReadFromJsonAsync<JsonElement>();
        var attemptId = ticket.GetProperty("attemptId").GetGuid();

        // A real code could be 000000; that one-in-a-million flake is accepted.
        var wrong = new { attemptId, code = "000000" };

        for (var i = 1; i <= 5; i++)
        {
            await AssertProblemAsync(wrong, HttpStatusCode.BadRequest, AuthErrorTypes.CodeInvalid);
        }

        await AssertProblemAsync(wrong, HttpStatusCode.TooManyRequests, AuthErrorTypes.AttemptsExhausted);
    }

    private async Task AssertProblemAsync(object body, HttpStatusCode status, string type)
    {
        var response = await _client.PostAsJsonAsync("/auth/register/confirm", body);
        Assert.Equal(status, response.StatusCode);

        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(type, problem!.Type);
    }
}

using System.Net;
using System.Text;
using System.Text.Json;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Persistence;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Domain;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Register;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Confirm;

public class ConfirmConcurrencyTests(WebApplicationFactory<Program> factory)
: IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client = factory
        .WithWebHostBuilder(builder => builder
            .ConfigureLogging(logging => logging.ClearProviders())
            .ConfigureTestServices(s => s.AddSingleton<IEmailSender, NoopEmailSender>())
        )
        .CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });

    [Fact]
    public async Task Confirm_OnlyOneOfTenSimultaneousRequestsSucceeds()
    {
        (Guid attemptId, string code) = await RegisterPendingUserAsync();

        HttpResponseMessage[] responses = await Task.WhenAll(
            Enumerable.Range(0, 10).Select(_ => ConfirmAsync(attemptId, code)));

        var statuses = responses.Select(r => (int)r.StatusCode).OrderBy(x => x).ToArray();

        Assert.True(
            1 == responses.Count(r => r.StatusCode == HttpStatusCode.OK),
            $"expected exactly one 200, got: {string.Join(",", statuses)}");

        Assert.True(
            9 == responses.Count(r => r.StatusCode == HttpStatusCode.BadRequest),
            $"expected nine 400, got: {string.Join(",", statuses)}");
    }

    [Fact]
    public async Task Confirm_AfterASuccessfulConfirm_LeavesTheUserActiveAndTheChallengeConsumed()
    {
        (Guid attemptId, string code) = await RegisterPendingUserAsync();

        await ConfirmAsync(attemptId, code);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var challenge = db.RegistrationChallenges.Single(c => c.Id == attemptId);
        Assert.NotNull(challenge.ConsumedAt);

        var user = db.Users.Single(u => u.Id == challenge.UserId);
        Assert.Equal(UserStatus.Active, user.Status);
    }

    private async Task<(Guid AttemptId, string Code)> RegisterPendingUserAsync()
    {
        var email = $"confirm-race-{Guid.NewGuid():N}@example.com";

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var codeOptions = scope.ServiceProvider.GetRequiredService<IOptions<CodeOptions>>().Value;

            User user = User.Register(email, "hash", requireConfirmation: true);
            db.Users.Add(user);

            (ChallengeIssuance issuance, string secret, _, _) =
                ConfirmationChallenge.New(ChallengeMethod.Otp, codeOptions, new ResendOptions
                {
                    CooldownSeconds = 60,
                    PerMinute = 5,
                });

            db.RegistrationChallenges.Add(new RegistrationChallenge
            {
                Id = issuance.Id,
                UserId = user.Id,
                SecretHash = issuance.SecretHash,
                Method = issuance.Method,
                ExpiresAt = issuance.ExpiresAt,
                LastSentAt = issuance.IssuedAt,
            });

            await db.SaveChangesAsync();

            return (issuance.Id, secret);
        }
    }

    private Task<HttpResponseMessage> ConfirmAsync(Guid attemptId, string code) =>
        _client.PostAsync("/auth/register/confirm", new StringContent(
            JsonSerializer.Serialize(new { attemptId, code }),
            Encoding.UTF8, "application/json"));
}

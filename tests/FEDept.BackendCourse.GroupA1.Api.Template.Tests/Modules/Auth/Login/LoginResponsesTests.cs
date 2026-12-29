using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Login;

public class LoginResponsesTests
{
    private static (IResult Result, HttpResponse Response) Map(LoginResult result)
    {
        var response = new DefaultHttpContext().Response;
        return (LoginResponses.From(result, response), response);
    }

    [Fact]
    public void Success_Is204WithBothCookies()
    {
        var (result, response) = Map(new LoginResult.Success(new TokenPair("a", "r")));

        Assert.IsType<NoContent>(result);
        Assert.Equal(2, response.Headers.SetCookie.Count);
    }

    [Fact]
    public void InvalidCredentials_Is401WithoutCookies()
    {
        var (result, response) = Map(new LoginResult.InvalidCredentials());

        Assert.Equal(401, ((IStatusCodeHttpResult)result).StatusCode);
        Assert.Equal(0, response.Headers.SetCookie.Count);
    }

    [Fact]
    public void Unavailable_Is503WithoutCookies()
    {
        var (result, response) = Map(new LoginResult.Unavailable());

        Assert.Equal(503, ((IStatusCodeHttpResult)result).StatusCode);
        Assert.Equal(0, response.Headers.SetCookie.Count);
    }

    [Fact]
    public void InvalidRequest_Is400WithoutCookies()
    {
        var errors = new Dictionary<string, string[]> { ["email"] = ["Email is required"] };
        var (result, response) = Map(new LoginResult.InvalidRequest(errors));

        Assert.Equal(400, ((IStatusCodeHttpResult)result).StatusCode);
        Assert.Equal(0, response.Headers.SetCookie.Count);
    }

    private static ConfirmationTicket Ticket() =>
        new(FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm.ChallengeMethod.Otp,
            Guid.NewGuid(), DateTimeOffset.UtcNow.AddMinutes(10), TimeSpan.FromMinutes(10), TimeSpan.FromSeconds(60));

    [Fact]
    public void ConfirmationRequired_Is202WithoutCookies()
    {
        var (result, response) = Map(new LoginResult.ConfirmationRequired(Ticket()));

        Assert.Equal(202, ((IStatusCodeHttpResult)result).StatusCode);
        Assert.Equal(0, response.Headers.SetCookie.Count);
    }

    [Fact]
    public async Task Throttled_Is429WithRetryAfterRoundedUp()
    {
        var (result, response) = Map(new LoginResult.Throttled(TimeSpan.FromSeconds(12.2)));
        var context = new DefaultHttpContext();
        context.RequestServices = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider();

        await result.ExecuteAsync(context);

        Assert.Equal(429, context.Response.StatusCode);
        Assert.Equal("13", context.Response.Headers.RetryAfter.ToString());
        Assert.Equal(0, response.Headers.SetCookie.Count);
    }

    [Fact]
    public async Task FailureLimited_Is429WithItsOwnTypeAndRetryAfterRoundedUp()
    {
        var (result, response) = Map(new LoginResult.FailureLimited(TimeSpan.FromSeconds(840.1)));
        var context = new DefaultHttpContext();
        context.RequestServices = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider();
        context.Response.Body = new MemoryStream();

        await result.ExecuteAsync(context);

        context.Response.Body.Position = 0;
        string body = await new StreamReader(context.Response.Body).ReadToEndAsync();
        Assert.Equal(429, context.Response.StatusCode);
        Assert.Equal("841", context.Response.Headers.RetryAfter.ToString());
        Assert.Contains(AuthErrorTypes.LoginFailureLimit, body);
        Assert.Equal(0, response.Headers.SetCookie.Count);
    }

    [Fact]
    public void MailFailed_Is503AndKeepsTheAttemptIdForResend()
    {
        ConfirmationTicket ticket = Ticket();
        var (result, response) = Map(new LoginResult.MailFailed(ticket));

        Assert.Equal(503, ((IStatusCodeHttpResult)result).StatusCode);
        var body = Assert.IsType<ConfirmationMailFailedResponse>(((IValueHttpResult)result).Value);
        Assert.Equal(ticket.AttemptId, body.AttemptId);
        Assert.Equal((int)ticket.ResendAfter.TotalSeconds, body.RetryAfterSeconds);
        Assert.Equal(0, response.Headers.SetCookie.Count);
    }
}

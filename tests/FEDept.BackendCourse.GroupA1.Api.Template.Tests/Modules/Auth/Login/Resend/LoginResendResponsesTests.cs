using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login.Resend;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Login.Resend;

public class LoginResendResponsesTests
{
    private static ConfirmationTicket Ticket() =>
        new(ChallengeMethod.Otp, Guid.NewGuid(), DateTimeOffset.UtcNow.AddMinutes(10),
            TimeSpan.FromMinutes(10), TimeSpan.FromSeconds(60));

    [Fact]
    public void Accepted_Is202WithTheTicket()
    {
        ConfirmationTicket ticket = Ticket();

        IResult result = LoginResendResponses.From(new LoginResendResult.Accepted(ticket));

        Assert.Equal(202, ((IStatusCodeHttpResult)result).StatusCode);
        var body = Assert.IsType<ConfirmationTicketResponse>(((IValueHttpResult)result).Value);
        Assert.Equal(ticket.AttemptId, body.AttemptId);
        Assert.Equal("otp", body.Method);
    }

    [Fact]
    public void MailFailed_Is503AndKeepsTheTicketSoTheClientCanRetry()
    {
        ConfirmationTicket ticket = Ticket();

        IResult result = LoginResendResponses.From(new LoginResendResult.MailFailed(ticket));

        Assert.Equal(503, ((IStatusCodeHttpResult)result).StatusCode);
        var body = Assert.IsType<ConfirmationMailFailedResponse>(((IValueHttpResult)result).Value);
        Assert.Equal(ticket.AttemptId, body.AttemptId);
        Assert.Equal((int)ticket.ResendAfter.TotalSeconds, body.RetryAfterSeconds);
    }

    [Theory]
    [MemberData(nameof(Others))]
    public void EveryOtherOutcome_MapsToItsStatus(LoginResendResult outcome, int status) =>
        Assert.Equal(status, ((IStatusCodeHttpResult)LoginResendResponses.From(outcome)).StatusCode);

    public static TheoryData<LoginResendResult, int> Others() => new()
    {
        { new LoginResendResult.InvalidRequest(new Dictionary<string, string[]> { ["attemptId"] = ["x"] }), 400 },
        { new LoginResendResult.InvalidAttempt(), 400 },
        { new LoginResendResult.AttemptsExhausted(), 429 },
        { new LoginResendResult.Throttled(TimeSpan.FromSeconds(12)), 429 },
        { new LoginResendResult.Unavailable(), 503 },
    };

    [Fact]
    public async Task Throttled_CarriesRetryAfterRoundedUp()
    {
        var context = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider(),
        };

        await LoginResendResponses.From(new LoginResendResult.Throttled(TimeSpan.FromSeconds(12.2)))
            .ExecuteAsync(context);

        Assert.Equal(429, context.Response.StatusCode);
        Assert.Equal("13", context.Response.Headers.RetryAfter.ToString());
    }
}

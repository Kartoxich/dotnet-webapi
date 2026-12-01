using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Resend;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth;

public class AuthProblemTests
{
    private static readonly TimeSpan RetryAfter = TimeSpan.FromSeconds(90);

    [Fact]
    public void Response_CarriesTheTypeTitleAndStatus()
    {
        IResult result = AuthProblem.Response(
            AuthErrorTypes.CodeInvalid, "Code is not valid", StatusCodes.Status400BadRequest);

        var status = Assert.IsAssignableFrom<IStatusCodeHttpResult>(result);
        Assert.Equal(StatusCodes.Status400BadRequest, status.StatusCode);

        var problem = Assert.IsType<ProblemDetails>(Assert.IsAssignableFrom<IValueHttpResult>(result).Value);
        Assert.Equal(AuthErrorTypes.CodeInvalid, problem.Type);
        Assert.Equal("Code is not valid", problem.Title);
        Assert.Equal(StatusCodes.Status400BadRequest, problem.Status);
    }

    [Fact]
    public void Response_CarriesTheDetailWhenOneIsGiven()
    {
        IResult result = AuthProblem.Response(
            AuthErrorTypes.MailNotSent,
            "Confirmation email could not be sent",
            StatusCodes.Status503ServiceUnavailable,
            detail: "Try again later.");

        var problem = Assert.IsType<ProblemDetails>(Assert.IsAssignableFrom<IValueHttpResult>(result).Value);
        Assert.Equal("Try again later.", problem.Detail);
    }

    [Fact]
    public async Task Response_HeaderOnTheResultReachesTheResponse()
    {
        IResult result = ResendResponses.From(new ResendResult.Throttled(RetryAfter));
        var context = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection().AddLogging().BuildServiceProvider(),
        };

        await result.ExecuteAsync(context);

        Assert.Equal("90", context.Response.Headers.RetryAfter);
        Assert.Equal(StatusCodes.Status429TooManyRequests, context.Response.StatusCode);
        Assert.Equal("application/problem+json", context.Response.ContentType);
    }

    [Fact]
    public void Throttled_RoundsTheRetryAfterUpToWholeSeconds()
    {
        IResult result = ResendResponses.From(
            new ResendResult.Throttled(TimeSpan.FromMilliseconds(90500)));

        var context = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection().AddLogging().BuildServiceProvider(),
        };
        result.ExecuteAsync(context).GetAwaiter().GetResult();

        Assert.Equal("91", context.Response.Headers.RetryAfter);
    }
}

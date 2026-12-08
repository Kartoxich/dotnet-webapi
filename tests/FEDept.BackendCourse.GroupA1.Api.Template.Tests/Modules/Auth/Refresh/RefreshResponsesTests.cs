using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Refresh;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Refresh;

public class RefreshResponsesTests
{
    private static (IResult Result, HttpResponse Response) Map(RefreshResult result)
    {
        var response = new DefaultHttpContext().Response;
        return (RefreshResponses.From(result, response), response);
    }

    [Fact]
    public void Success_Is204WithBothCookies()
    {
        var (result, response) = Map(new RefreshResult.Success(new TokenPair("a", "r")));

        Assert.IsType<NoContent>(result);
        Assert.Equal(2, response.Headers.SetCookie.Count);
    }

    [Fact]
    public void InvalidSession_Is401WithoutCookies()
    {
        var (result, response) = Map(new RefreshResult.InvalidSession());

        Assert.Equal(401, ((IStatusCodeHttpResult)result).StatusCode);
        Assert.Equal(0, response.Headers.SetCookie.Count);
    }

    [Fact]
    public void Unavailable_Is503WithoutCookies()
    {
        var (result, response) = Map(new RefreshResult.Unavailable());

        Assert.Equal(503, ((IStatusCodeHttpResult)result).StatusCode);
        Assert.Equal(0, response.Headers.SetCookie.Count);
    }
}

using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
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
}

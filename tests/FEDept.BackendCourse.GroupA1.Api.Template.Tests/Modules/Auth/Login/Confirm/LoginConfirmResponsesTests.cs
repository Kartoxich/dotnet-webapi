using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login.Confirm;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Login.Confirm;

public class LoginConfirmResponsesTests
{
    private static (IResult Result, HttpResponse Response) Map(LoginConfirmResult result)
    {
        var response = new DefaultHttpContext().Response;
        return (LoginConfirmResponses.From(result, response), response);
    }

    [Fact]
    public void Success_Is204WithBothCookies()
    {
        var (result, response) = Map(new LoginConfirmResult.Success(new TokenPair("a", "r")));

        Assert.IsType<NoContent>(result);
        Assert.Equal(2, response.Headers.SetCookie.Count);
    }

    [Theory]
    [MemberData(nameof(NonSuccess))]
    public void EveryOtherOutcome_SetsNoCookies(LoginConfirmResult outcome, int status)
    {
        var (result, response) = Map(outcome);

        Assert.Equal(status, ((IStatusCodeHttpResult)result).StatusCode);
        Assert.Equal(0, response.Headers.SetCookie.Count);
    }

    public static TheoryData<LoginConfirmResult, int> NonSuccess() => new()
    {
        { new LoginConfirmResult.InvalidRequest(new Dictionary<string, string[]> { ["code"] = ["x"] }), 400 },
        { new LoginConfirmResult.InvalidCode(), 400 },
        { new LoginConfirmResult.AttemptsExhausted(), 429 },
        { new LoginConfirmResult.InvalidCredentials(), 401 },
        { new LoginConfirmResult.Unavailable(), 503 },
    };

    [Fact]
    public async Task InvalidCredentials_IsTheSameBodyAsTheLoginOne()
    {
        var (result, _) = Map(new LoginConfirmResult.InvalidCredentials());

        string body = await ReadAsync(result);

        Assert.Contains(AuthErrorTypes.InvalidCredentials, body);
    }

    [Fact]
    public async Task InvalidCodeAndExhausted_UseTheSharedConfirmProblems()
    {
        Assert.Contains(AuthErrorTypes.CodeInvalid, await ReadAsync(Map(new LoginConfirmResult.InvalidCode()).Result));
        Assert.Contains(
            AuthErrorTypes.AttemptsExhausted, await ReadAsync(Map(new LoginConfirmResult.AttemptsExhausted()).Result));
    }

    private static async Task<string> ReadAsync(IResult result)
    {
        var context = new DefaultHttpContext { RequestServices = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider() };
        context.Response.Body = new MemoryStream();

        await result.ExecuteAsync(context);

        context.Response.Body.Position = 0;
        return await new StreamReader(context.Response.Body).ReadToEndAsync();
    }
}

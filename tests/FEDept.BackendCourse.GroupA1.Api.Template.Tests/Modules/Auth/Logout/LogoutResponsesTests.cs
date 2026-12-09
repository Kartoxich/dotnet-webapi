using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Logout;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Logout;

public class LogoutResponsesTests
{
    [Fact]
    public void From_Is204AndClearsBothCookies()
    {
        var response = new DefaultHttpContext().Response;

        var result = LogoutResponses.From(response);

        Assert.IsType<NoContent>(result);
        Assert.Equal(2, response.Headers.SetCookie.Count);
    }
}

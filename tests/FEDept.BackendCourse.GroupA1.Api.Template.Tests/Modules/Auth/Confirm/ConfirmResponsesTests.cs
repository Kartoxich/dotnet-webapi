using System.Text.Json;
using System.Text.Json.Serialization;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Abstractions;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Tests.Modules.Auth.Confirm;

public class ConfirmResponsesTests
{
    private static readonly JsonSerializerOptions ApiJson = BuildApiJson();

    private static JsonSerializerOptions BuildApiJson()
    {
        JsonSerializerOptions options = new(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        return options;
    }

    [Fact]
    public void From_Success_Is200WithIdEmailAndActiveStatus()
    {
        var id = Guid.NewGuid();

        var result = ConfirmResponses.From(new ConfirmResult.Succeeded(id, "a@b.c"));

        var ok = Assert.IsType<Ok<ConfirmResponse>>(result);
        Assert.Equal(StatusCodes.Status200OK, ok.StatusCode);

        ConfirmResponse body = ok.Value!;
        Assert.Equal(id, body.Id);
        Assert.Equal("a@b.c", body.Email);
        Assert.Equal("active", body.Status);
    }

    [Fact]
    public void From_InvalidCode_Is400WithTheCodeInvalidType()
    {
        var result = ConfirmResponses.From(new ConfirmResult.InvalidCode());

        var problem = Assert.IsAssignableFrom<IStatusCodeHttpResult>(result);
        Assert.Equal(StatusCodes.Status400BadRequest, problem.StatusCode);
        Assert.Equal(AuthErrorTypes.CodeInvalid, ((ProblemDetails)((IValueHttpResult)result).Value!).Type);
    }

    [Fact]
    public void From_AttemptsExhausted_Is429()
    {
        var result = ConfirmResponses.From(new ConfirmResult.AttemptsExhausted());

        var problem = Assert.IsAssignableFrom<IStatusCodeHttpResult>(result);
        Assert.Equal(StatusCodes.Status429TooManyRequests, problem.StatusCode);
        Assert.Equal(AuthErrorTypes.AttemptsExhausted, ((ProblemDetails)((IValueHttpResult)result).Value!).Type);
    }

    [Fact]
    public void From_InvalidRequest_IsAValidationProblem()
    {
        var result = ConfirmResponses.From(new ConfirmResult.InvalidRequest(
            new Dictionary<string, string[]> { ["attemptId"] = ["Attempt id is required"] }));

        var problem = Assert.IsType<ValidationProblem>(result);
        Assert.Equal(StatusCodes.Status400BadRequest, problem.StatusCode);
        Assert.Contains("attemptId", problem.ProblemDetails.Errors.Keys);
    }

    [Fact]
    public void SuccessBody_SerialisesWithExactlyThreeFields()
    {
        var id = Guid.NewGuid();
        var result = ConfirmResponses.From(new ConfirmResult.Succeeded(id, "a@b.c"));
        var ok = Assert.IsType<Ok<ConfirmResponse>>(result);

        using JsonDocument json = JsonDocument.Parse(
            JsonSerializer.Serialize(ok.Value, ApiJson));
        JsonElement root = json.RootElement;

        Assert.Equal(id, root.GetProperty("id").GetGuid());
        Assert.Equal("a@b.c", root.GetProperty("email").GetString());
        Assert.Equal("active", root.GetProperty("status").GetString());
        Assert.Equal(3, root.EnumerateObject().Count());
    }
}

using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Confirm;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login.Confirm;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;

public static class ConfirmBodySchema
{
    public static Task Apply(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken ct)
    {
        Type type = context.JsonTypeInfo.Type;
        if (type != typeof(ConfirmRequest) && type != typeof(LoginConfirmRequest))
        {
            return Task.CompletedTask;
        }

        schema.Required = null;
        List<IOpenApiSchema> choices = [Choice("token"), Choice("attemptId", "code")];

        if (type == typeof(ConfirmRequest))
        {
            schema.AnyOf = choices;
        }
        else
        {
            schema.OneOf = choices;
        }

        return Task.CompletedTask;
    }

    private static OpenApiSchema Choice(params string[] names) => new()
    {
        Required = new HashSet<string>(names),
        Properties = names.ToDictionary(
            name => name, IOpenApiSchema (_) => new OpenApiSchema { Type = JsonSchemaType.String }),
    };
}

using System.Text.Json;
using System.Text.Json.Serialization;
using FEDept.BackendCourse.GroupA1.Api.Template.Extensions;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Errors;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Persistence;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Login;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Auth.Csrf;
using FEDept.BackendCourse.GroupA1.Api.Template.Modules.Health;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddSpecificationSettingNames();
var connectionString = builder.Configuration.GetConnectionString("Default");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException("Missing ConnectionStrings:Default");
}

builder.Services.AddOpenApi(options => options.AddSchemaTransformer(ConfirmBodySchema.Apply))
    .AddAppOptions(builder.Configuration)
    .AddAppTelemetry()
    .AddProblemDetails()
    .AddExceptionHandler<BadRequestExceptionHandler>()
    .AddExceptionHandler<DatabaseUnavailableExceptionHandler>()
    .Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = true)
    .AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString))
    .AddAuthModule()
    .ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(
        new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));
builder.Logging.AddAppTelemetry();

var app = builder.Build();

app.Services.GetRequiredService<DummyPasswordHash>();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}

app.UseExceptionHandler();
app.UseMiddleware<UnsupportedMediaTypeAuditMiddleware>();
if (app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}
else
{
    app.UseHsts();
}

app.UseCors();
if (!app.Environment.IsDevelopment())
{
    app.UseMiddleware<HttpsOnlyMiddleware>();
}

app.UseAuthentication();
app.UseAuthorization();

app.UseMiddleware<CsrfMiddleware>();
app.UseRateLimiter();

app.MapHealthEndpoints(connectionString);
app.MapAuthEndpoints();

app.Run();

public partial class Program;

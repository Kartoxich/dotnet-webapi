namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public required string AccessSecret { get; init; }
    public required string RefreshSecret { get; init; }
    public required string Issuer { get; init; }
    public required string Audience { get; init; }
}

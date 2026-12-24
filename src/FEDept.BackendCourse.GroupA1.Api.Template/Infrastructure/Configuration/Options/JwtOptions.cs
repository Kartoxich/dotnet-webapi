namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string AccessSecret { get; init; } = string.Empty;
    public string RefreshSecret { get; init; } = string.Empty;
    public string Issuer { get; init; } = string.Empty;
    public string Audience { get; init; } = string.Empty;
}

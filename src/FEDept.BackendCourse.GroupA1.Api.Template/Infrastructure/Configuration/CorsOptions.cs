namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration;

public sealed class CorsOptions
{
    public const string SectionName = "Cors";

    public string? TrustedOrigin { get; init; }
    public bool CrossSite { get; init; }
}

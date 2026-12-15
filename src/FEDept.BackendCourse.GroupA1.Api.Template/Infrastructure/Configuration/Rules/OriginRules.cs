namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Rules;

public static class OriginRules
{
    public static bool IsValidOrigin(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out Uri? uri)
        && uri.Scheme is "http" or "https"
        && value == uri.GetLeftPart(UriPartial.Authority);
}

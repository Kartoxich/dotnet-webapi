using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Rules;
using Microsoft.Extensions.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.OptionsValidators;

public sealed class CorsOptionsValidator : IValidateOptions<CorsOptions>
{
    private const string S = CorsOptions.SectionName;

    public ValidateOptionsResult Validate(string? name, CorsOptions options)
    {
        var errors = new List<string>();
        var hasOrigin = !string.IsNullOrWhiteSpace(options.TrustedOrigin);

        if (hasOrigin && !OriginRules.IsValidOrigin(options.TrustedOrigin))
        {
            errors.Add($"{S}:{nameof(options.TrustedOrigin)} must be scheme://host[:port] with no path or trailing slash.");
        }

        if (options.CrossSite && !hasOrigin)
        {
            errors.Add($"{S}:{nameof(options.CrossSite)} requires {S}:{nameof(options.TrustedOrigin)}.");
        }

        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }
}

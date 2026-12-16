using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Rules;
using Microsoft.Extensions.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.OptionsValidators;

public sealed class JwtOptionsValidator(IOptions<CodeOptions> code) : IValidateOptions<JwtOptions>
{
    private const string S = JwtOptions.SectionName;

    public ValidateOptionsResult Validate(string? name, JwtOptions options)
    {
        var errors = new List<string>();

        if (!SecretRules.IsValid(options.AccessSecret))
        {
            errors.Add($"{S}:{nameof(options.AccessSecret)} must be at least {SecretRules.MinBytes} bytes.");
        }

        if (!SecretRules.IsValid(options.RefreshSecret))
        {
            errors.Add($"{S}:{nameof(options.RefreshSecret)} must be at least {SecretRules.MinBytes} bytes.");
        }

        if (!SecretRules.AllDistinct(
                options.AccessSecret,
                options.RefreshSecret,
                code.Value.Key))
        {
            errors.Add($"{S}:AccessSecret, {S}:RefreshSecret and Code:Key must all differ.");
        }

        if (string.IsNullOrWhiteSpace(options.Issuer))
        {
            errors.Add($"{S}:{nameof(options.Issuer)} is required.");
        }

        if (string.IsNullOrWhiteSpace(options.Audience))
        {
            errors.Add($"{S}:{nameof(options.Audience)} is required.");
        }

        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }
}

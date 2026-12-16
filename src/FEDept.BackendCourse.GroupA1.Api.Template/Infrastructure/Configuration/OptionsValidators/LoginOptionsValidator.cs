using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Rules;
using Microsoft.Extensions.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.OptionsValidators;

public sealed class LoginOptionsValidator(
    IOptions<CodeOptions> code,
    IOptions<JwtOptions> jwt)
    : IValidateOptions<LoginOptions>
{
    private const string S = LoginOptions.SectionName;

    public ValidateOptionsResult Validate(string? name, LoginOptions options)
    {
        var errors = new List<string>();

        if (!SecretRules.IsValid(options.ChallengeHmacKey))
        {
            errors.Add($"{S}:{nameof(options.ChallengeHmacKey)} must be at least {SecretRules.MinBytes} bytes.");
        }

        if (!SecretRules.AllDistinct(
                options.ChallengeHmacKey,
                jwt.Value.AccessSecret,
                jwt.Value.RefreshSecret,
                code.Value.Key
            ))
        {
            errors.Add($"{S}:ChallengeHmacKey must differ from {JwtOptions.SectionName} secrets and Code:Key.");
        }

        if (options.EmailConfirmationMethod is not ("otp" or "magic_link"))
        {
            errors.Add($"{S}:{nameof(options.EmailConfirmationMethod)} must be one of: otp, magic_link.");
        }

        if (options.PerMinute <= 0)
        {
            errors.Add($"{S}:{nameof(options.PerMinute)} must be greater than zero.");
        }

        if (options.FailureLimit <= 0)
        {
            errors.Add($"{S}:{nameof(options.FailureLimit)} must be greater than zero.");
        }

        if (options.FailureWindowMinutes <= 0)
        {
            errors.Add($"{S}:{nameof(options.FailureWindowMinutes)} must be greater than zero.");
        }

        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }
}

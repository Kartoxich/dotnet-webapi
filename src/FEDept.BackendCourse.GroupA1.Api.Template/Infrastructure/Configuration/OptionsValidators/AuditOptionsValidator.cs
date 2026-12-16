using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Options;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Rules;
using Microsoft.Extensions.Options;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.OptionsValidators;

public sealed class AuditOptionsValidator(
    IOptions<CodeOptions> code,
    IOptions<JwtOptions> jwt,
    IOptions<LoginOptions> login) : IValidateOptions<AuditOptions>
{

    private const string S = AuditOptions.SectionName;

    public ValidateOptionsResult Validate(string? name, AuditOptions options)
    {
        var errors = new List<string>();

        if (!SecretRules.IsValid(options.UnknownUserKey))
        {
            errors.Add($"{S}:{nameof(options.UnknownUserKey)} must be at least {SecretRules.MinBytes} bytes.");
        }

        if (!SecretRules.AllDistinct(
                options.UnknownUserKey,
                jwt.Value.AccessSecret,
                jwt.Value.RefreshSecret,
                code.Value.Key,
                login.Value.ChallengeHmacKey
            ))
        {
            errors.Add($"{S}:UnknownUserKey must differ from {JwtOptions.SectionName} secrets, Code:Key and {LoginOptions.SectionName}:ChallengeHmacKey.");
        }

        return errors.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(errors);
    }
}

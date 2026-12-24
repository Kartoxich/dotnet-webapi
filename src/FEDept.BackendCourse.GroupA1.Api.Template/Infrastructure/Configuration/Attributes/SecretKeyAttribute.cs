using System.ComponentModel.DataAnnotations;
using FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Rules;

namespace FEDept.BackendCourse.GroupA1.Api.Template.Infrastructure.Configuration.Attributes;

/// <summary>A secret must be non-blank and at least <see cref="SecretRules.MinBytes"/> bytes in UTF-8.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class SecretKeyAttribute : ValidationAttribute
{
    public override bool IsValid(object? value) => SecretRules.IsValid(value as string);
}

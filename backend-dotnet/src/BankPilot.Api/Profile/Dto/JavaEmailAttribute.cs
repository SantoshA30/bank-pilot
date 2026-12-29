using System.ComponentModel.DataAnnotations;

namespace BankPilot.Profile.Dto;

/// <summary>Mirrors Bean Validation's @Email: null and empty values are valid (left to the mandatory check).</summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class JavaEmailAttribute : ValidationAttribute
{
    private static readonly EmailAddressAttribute Inner = new();

    public override bool IsValid(object? value) =>
        value is null || (value is string s && (s.Length == 0 || Inner.IsValid(s)));
}

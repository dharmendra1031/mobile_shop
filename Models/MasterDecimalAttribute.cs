using System.ComponentModel.DataAnnotations;

namespace Garage_spare_parts.Models;

// Validation only: do not change SQL precision or round user-entered values.
[AttributeUsage(AttributeTargets.Property)]
public sealed class MasterDecimalAttribute : ValidationAttribute
{
    public MasterDecimalAttribute() : base("Use at most 3 decimal places.") { }
    public override bool IsValid(object? value) => value is null || value is decimal number && decimal.Round(number,3)==number;
}

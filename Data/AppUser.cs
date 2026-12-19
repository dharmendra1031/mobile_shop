using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations;

namespace Garage_spare_parts.Data;

public sealed class AppUser : IdentityUser<int>
{
    public int RoleId { get; set; }
    [StringLength(150)] public string? Name { get; set; }
    [StringLength(150)] public string? ArabicName { get; set; }
    [StringLength(8), RegularExpression("[0-9]{8}", ErrorMessage = "Enter exactly 8 digits.")] public string? Mobile { get; set; }
    [StringLength(12)] public string? CivilId { get; set; }
    [StringLength(250)] public string? Address { get; set; }
}

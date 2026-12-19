using System.ComponentModel.DataAnnotations;

namespace Garage_spare_parts.Models;

public class LoginInput
{
    [Required(ErrorMessage = "{0} is required."), StringLength(256, ErrorMessage = "{0} must be at most {1} characters.")] public string UserName { get; set; } = "";
    [Required(ErrorMessage = "{0} is required."), DataType(DataType.Password), StringLength(256, ErrorMessage = "{0} must be at most {1} characters.")] public string Password { get; set; } = "";
    public bool RememberMe { get; set; }
}

public class ChangePasswordInput
{
    [Required(ErrorMessage = "{0} is required."), StringLength(256, ErrorMessage = "{0} must be at most {1} characters."), DataType(DataType.Password)]
    [Display(Name = "Current password")]
    public string CurrentPassword { get; set; } = "";

    [Required(ErrorMessage = "{0} is required."), StringLength(128, MinimumLength = 10, ErrorMessage = "{0} must be between {2} and {1} characters."), DataType(DataType.Password)]
    [Display(Name = "New password")]
    public string NewPassword { get; set; } = "";

    [Required(ErrorMessage = "{0} is required."), Compare(nameof(NewPassword), ErrorMessage = "{0} must match {1}."), DataType(DataType.Password)]
    [Display(Name = "Confirm new password")]
    public string ConfirmPassword { get; set; } = "";
}

public class LoginAudit
{
    public long Id { get; set; }
    public int? UserId { get; set; }
    public int? BranchId { get; set; }
    public DateTime OccurredUtc { get; set; }
    public bool Succeeded { get; set; }
}

public record LoginHistoryRow(long Id, DateTime OccurredUtc, string? UserName, string? BranchName, bool Succeeded);
public record LoginHistoryPage(IReadOnlyList<LoginHistoryRow> Rows, long? Next);

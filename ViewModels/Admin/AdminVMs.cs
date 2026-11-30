using System.ComponentModel.DataAnnotations;
using CondoCare.Validation;
using Microsoft.AspNetCore.Mvc;

namespace CondoCare.ViewModels.Admin;

public class UnitVM
{
    public int UnitId { get; set; }

    [Required, MaxLength(10), RegularExpression(@"^[A-Za-z0-9]+$", ErrorMessage = "Block may contain letters and digits only.")]
    public string Block { get; set; } = "";

    [Required, Range(0, 99)]
    public int? Floor { get; set; }

    [Required, MaxLength(10), RegularExpression(@"^[A-Za-z0-9-]+$", ErrorMessage = "Unit number may contain letters, digits and dashes only.")]
    [Display(Name = "Unit number")]
    public string UnitNo { get; set; } = "";

    [Display(Name = "Registration code")]
    public string? RegistrationCode { get; set; }
}

public class UserVM
{
    public int UserId { get; set; }

    [Required, StringLength(50, MinimumLength = 2, ErrorMessage = "Name must be 2 to 50 characters.")]
    public string Name { get; set; } = "";

    [Required, EmailAddress, MaxLength(100)]
    [Remote("CheckEmail", "User", AdditionalFields = nameof(UserId), ErrorMessage = "This email is already in use.")]
    public string Email { get; set; } = "";

    [MyPhone, MaxLength(20)]
    public string? Phone { get; set; }

    [Required, RegularExpression("^(Admin|Resident|Technician|Guard)$", ErrorMessage = "Choose a valid role.")]
    public string Role { get; set; } = "Resident";

    [RequiredIf(nameof(Role), "Resident", ErrorMessage = "Choose Owner or Tenant for a resident.")]
    [RegularExpression("^(Owner|Tenant)$", ErrorMessage = "Resident type must be Owner or Tenant.")]
    [Display(Name = "Resident type")]
    public string? ResidentType { get; set; }

    [RequiredIf(nameof(Role), "Resident", ErrorMessage = "A resident must be assigned to a unit.")]
    [Display(Name = "Unit")]
    public int? UnitId { get; set; }

    [Required, RegularExpression("^(Pending|Active|Inactive)$")]
    public string Status { get; set; } = "Active";

    // Required only when creating a user.
    [StrongPassword, DataType(DataType.Password)]
    [Display(Name = "Initial password")]
    public string? Password { get; set; }
}

public class ApproveVM
{
    public int UserId { get; set; }

    [Required, RegularExpression("^(Owner|Tenant)$", ErrorMessage = "Choose Owner or Tenant.")]
    [Display(Name = "Resident type")]
    public string ResidentType { get; set; } = "Tenant";
}

public class ImportRowResult
{
    public int Line { get; set; }
    public string Raw { get; set; } = "";
    public List<string> Errors { get; set; } = [];
    public bool Ok => Errors.Count == 0;
    public string Summary { get; set; } = "";
}

public class ImportResultVM
{
    public string FileName { get; set; } = "";
    public List<ImportRowResult> Rows { get; set; } = [];
    public int UnitsCreated { get; set; }
    public int ResidentsCreated { get; set; }
    public string? ErrorReportKey { get; set; }
}

public class AnnouncementVM
{
    public int AnnouncementId { get; set; }

    [Required, MaxLength(100)]
    public string Title { get; set; } = "";

    [Required, MaxLength(2000)]
    public string Content { get; set; } = "";

    [Required, RegularExpression("^(General|Maintenance|Event|Emergency)$", ErrorMessage = "Choose a category from the list.")]
    public string Category { get; set; } = "General";

    [Required, Display(Name = "Publish date and time")]
    [DataType(DataType.DateTime)]
    public DateTime? PublishAt { get; set; }
}

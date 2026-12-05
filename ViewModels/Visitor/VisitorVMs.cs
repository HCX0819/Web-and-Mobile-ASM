using System.ComponentModel.DataAnnotations;
using CondoCare.Validation;

namespace CondoCare.ViewModels.Visitor;

public class VisitorPassVM
{
    [Required, StringLength(50, MinimumLength = 2, ErrorMessage = "Visitor name must be 2 to 50 characters.")]
    [Display(Name = "Visitor name")]
    public string VisitorName { get; set; } = "";

    [Required(ErrorMessage = "Enter the visitor's phone number."), MyPhone, MaxLength(20)]
    [Display(Name = "Visitor phone number")]
    public string VisitorPhone { get; set; } = "";

    [VehiclePlate, MaxLength(15)]
    [Display(Name = "Vehicle plate (optional)")]
    public string? VehiclePlate { get; set; }

    [Required, FutureDate(30, ErrorMessage = "Visit date cannot be in the past and must be within 30 days.")]
    [Display(Name = "Visit date")]
    public DateOnly? VisitDate { get; set; }
}

// Result of looking up a pass at the gate (FR-10.3).
public class PassCheckResult
{
    public bool Found { get; set; }
    public bool CanCheckIn { get; set; }
    public bool CanCheckOut { get; set; }
    public string Message { get; set; } = "";
    public int? VisitorPassId { get; set; }
    public string? VisitorName { get; set; }
    public string? VisitorPhone { get; set; }
    public string? VehiclePlate { get; set; }
    public string? VisitDate { get; set; }
    public string? Host { get; set; }
    public string? Unit { get; set; }
    public string? Status { get; set; }
    public string? CheckInTime { get; set; }
}

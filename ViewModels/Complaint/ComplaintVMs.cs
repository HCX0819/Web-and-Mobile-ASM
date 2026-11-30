using System.ComponentModel.DataAnnotations;
using CondoCare.Validation;

namespace CondoCare.ViewModels.Complaint;

public class ComplaintVM
{
    [Required(ErrorMessage = "Choose a category.")]
    public string Category { get; set; } = "";

    [Required, MaxLength(100)]
    public string Title { get; set; } = "";

    [Required, StringLength(1000, MinimumLength = 10, ErrorMessage = "Description must be 10 to 1000 characters.")]
    public string Description { get; set; } = "";

    [PhotoFile]
    [Display(Name = "Photo (optional)")]
    public IFormFile? Photo { get; set; }
}

public class ComplaintUpdateVM
{
    public int ComplaintId { get; set; }

    [Required(ErrorMessage = "Choose the new status.")]
    [Display(Name = "New status")]
    public string Status { get; set; } = "";

    // Required when rejecting (checked in the controller, because it depends on the status).
    [MaxLength(1000)]
    [RequiredIf(nameof(Status), "Rejected", ErrorMessage = "Please give the reason for rejecting.")]
    public string? Remarks { get; set; }
}

public class AssignVM
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Choose a technician.")]
    [Display(Name = "Technician")]
    public int? TechnicianId { get; set; }

    [MaxLength(1000)]
    public string? Remarks { get; set; }
}

public class FeedbackVM
{
    public int ComplaintId { get; set; }

    [Required(ErrorMessage = "Please choose a rating."), Range(1, 5, ErrorMessage = "Rating must be 1 to 5.")]
    public int? Rating { get; set; }

    [MaxLength(300)]
    [Display(Name = "Comment")]
    public string? Feedback { get; set; }
}

public class ServiceVM
{
    public int ServiceId { get; set; }

    [Required, MaxLength(50)]
    public string Name { get; set; } = "";

    [MaxLength(300)]
    public string? Description { get; set; }

    [Required, Range(0, 1000, ErrorMessage = "Fee must be between RM 0 and RM 1000.")]
    [Display(Name = "Fee (RM)")]
    public decimal? Fee { get; set; }

    [Display(Name = "Active")]
    public bool IsActive { get; set; } = true;
}

public class ServiceRequestVM
{
    [Required(ErrorMessage = "Choose a service.")]
    [Display(Name = "Service")]
    public int? ServiceId { get; set; }

    [Required, FutureDate(30, ErrorMessage = "Preferred date must be today or later and within 30 days.")]
    [Display(Name = "Preferred date")]
    public DateOnly? PreferredDate { get; set; }

    [Required, TimeRange(8, 18)]
    [Display(Name = "Preferred time")]
    public TimeOnly? PreferredTime { get; set; }

    [MaxLength(300)]
    public string? Remarks { get; set; }
}

public class RequestUpdateVM
{
    public int ServiceRequestId { get; set; }

    [Required(ErrorMessage = "Choose the new status.")]
    [Display(Name = "New status")]
    public string Status { get; set; } = "";

    [MaxLength(300)]
    public string? Remarks { get; set; }
}

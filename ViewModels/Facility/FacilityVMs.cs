using System.ComponentModel.DataAnnotations;
using CondoCare.Validation;

namespace CondoCare.ViewModels.Facility;

public class FacilityVM
{
    public int FacilityId { get; set; }

    [Required, MaxLength(50)]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "Choose a category from the list.")]
    public string Category { get; set; } = "";

    [Required, MaxLength(1000)]
    public string Description { get; set; } = "";

    [Required, Display(Name = "Opening time")]
    public TimeOnly? OpenTime { get; set; }

    [Required, Display(Name = "Closing time")]
    [GreaterThan(nameof(OpenTime), ErrorMessage = "Closing time must be after opening time.")]
    public TimeOnly? CloseTime { get; set; }

    [Required, Range(0, 500, ErrorMessage = "Fee must be between RM 0 and RM 500.")]
    [Display(Name = "Fee per booking (RM)")]
    public decimal? Fee { get; set; }

    [Display(Name = "Requires admin approval")]
    public bool RequiresApproval { get; set; }

    [Required, Range(1, 10, ErrorMessage = "Booking limit per day must be at least 1.")]
    [Display(Name = "Bookings per resident per day")]
    public int? MaxBookingsPerDay { get; set; } = 1;

    [Display(Name = "Active (open for booking)")]
    public bool IsActive { get; set; } = true;

    [PhotoFile]
    public IFormFile? Photo { get; set; }

    public string? PhotoFileName { get; set; }
    public bool RemovePhoto { get; set; }
}

public class BlockedSlotVM
{
    public int FacilityId { get; set; }

    [Required, FutureDate]
    public DateOnly? Date { get; set; }

    [Required, Display(Name = "Start time")]
    public TimeOnly? StartTime { get; set; }

    [Required, Display(Name = "End time")]
    [GreaterThan(nameof(StartTime), ErrorMessage = "End time must be after start time.")]
    public TimeOnly? EndTime { get; set; }

    [Required, MaxLength(200)]
    public string Reason { get; set; } = "";
}

public class BookingVM
{
    [Required]
    public int FacilityId { get; set; }

    [Required, FutureDate(30, ErrorMessage = "Date must be today or later and within 30 days.")]
    public DateOnly? Date { get; set; }

    [Required, WholeHour, Display(Name = "Start time")]
    public TimeOnly? StartTime { get; set; }

    [Required, WholeHour, Display(Name = "End time")]
    [GreaterThan(nameof(StartTime), ErrorMessage = "End time must be after start time.")]
    public TimeOnly? EndTime { get; set; }
}

public class BookPageVM
{
    public Models.Facility Facility { get; set; } = null!;
    public BookingVM Form { get; set; } = new();
}

public class RejectVM
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Please give a reason."), MaxLength(200)]
    public string Reason { get; set; } = "";
}

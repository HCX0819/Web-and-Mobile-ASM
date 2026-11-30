using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Models;

// Category: Sports, Function Rooms and BBQ, ...
[Index(nameof(Name), IsUnique = true)]
public class Facility
{
    public int FacilityId { get; set; }

    [Required, MaxLength(50)]
    public string Name { get; set; } = "";

    [Required, MaxLength(50)]
    public string Category { get; set; } = "";

    [Required, MaxLength(1000)]
    public string Description { get; set; } = "";

    [MaxLength(100)]
    public string? PhotoFileName { get; set; }

    public TimeOnly OpenTime { get; set; }
    public TimeOnly CloseTime { get; set; }

    [Precision(10, 2)]
    public decimal Fee { get; set; }

    public bool RequiresApproval { get; set; }
    public int MaxBookingsPerDay { get; set; }
    public bool IsActive { get; set; }

    public List<Booking> Bookings { get; set; } = [];
    public List<BlockedSlot> BlockedSlots { get; set; } = [];
}

using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Models;

// Status: Registered, CheckedIn, CheckedOut, Cancelled, Expired.
[Index(nameof(QrCode), IsUnique = true)]
public class VisitorPass
{
    public int VisitorPassId { get; set; }

    [Required, MaxLength(50)]
    public string VisitorName { get; set; } = "";

    [Required, MaxLength(20)]
    public string VisitorPhone { get; set; } = "";

    [MaxLength(15)]
    public string? VehiclePlate { get; set; }

    public DateOnly VisitDate { get; set; }

    [Required, MaxLength(100)]
    public string QrCode { get; set; } = "";

    [Required, MaxLength(20)]
    public string Status { get; set; } = "";

    public DateTime? CheckInTime { get; set; }
    public DateTime? CheckOutTime { get; set; }

    public int UserId { get; set; }
    [DeleteBehavior(DeleteBehavior.Restrict)]
    public User User { get; set; } = null!;
}

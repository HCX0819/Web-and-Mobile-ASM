using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Models;

// Status: PendingApproval, PendingPayment, Confirmed, Completed, Cancelled, Rejected, NoShow.
public class Booking
{
    public int BookingId { get; set; }

    public DateOnly Date { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }

    [Required, MaxLength(20)]
    public string Status { get; set; } = "";

    [MaxLength(200)]
    public string? RejectReason { get; set; }

    public int FacilityId { get; set; }
    [DeleteBehavior(DeleteBehavior.Restrict)]
    public Facility Facility { get; set; } = null!;

    public int UserId { get; set; }
    [DeleteBehavior(DeleteBehavior.Restrict)]
    public User User { get; set; } = null!;

    public List<Invoice> Invoices { get; set; } = [];
}

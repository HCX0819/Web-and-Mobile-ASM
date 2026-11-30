using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Models;

// Type: Maintenance, Booking, Parking, Service, Other.
// Status: Unpaid, Paid, Overdue, Cancelled, Refunded.
[Index(nameof(InvoiceNo), IsUnique = true)]
public class Invoice
{
    public int InvoiceId { get; set; }

    [Required, MaxLength(20)]
    public string InvoiceNo { get; set; } = "";

    [Required, MaxLength(20)]
    public string Type { get; set; } = "";

    [Precision(10, 2)]
    public decimal Amount { get; set; }

    public DateTime IssuedAt { get; set; }
    public DateOnly DueDate { get; set; }

    [Required, MaxLength(20)]
    public string Status { get; set; } = "";

    public int UnitId { get; set; }
    [DeleteBehavior(DeleteBehavior.Restrict)]
    public Unit Unit { get; set; } = null!;

    public int? PayerId { get; set; }
    [DeleteBehavior(DeleteBehavior.Restrict)]
    [InverseProperty(nameof(User.Invoices))]
    public User? Payer { get; set; }

    // At most one of these is set, depending on Type.
    public int? BookingId { get; set; }
    [DeleteBehavior(DeleteBehavior.Restrict)]
    public Booking? Booking { get; set; }

    public int? ParkingRentalId { get; set; }
    [DeleteBehavior(DeleteBehavior.Restrict)]
    public ParkingRental? ParkingRental { get; set; }

    public int? ServiceRequestId { get; set; }
    [DeleteBehavior(DeleteBehavior.Restrict)]
    public ServiceRequest? ServiceRequest { get; set; }

    public List<Payment> Payments { get; set; } = [];
}

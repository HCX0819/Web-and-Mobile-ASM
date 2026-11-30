using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Models;

// Status: Requested, Confirmed, InProgress, Completed, Cancelled.
public class ServiceRequest
{
    public int ServiceRequestId { get; set; }

    public DateOnly PreferredDate { get; set; }
    public TimeOnly PreferredTime { get; set; }

    [Required, MaxLength(20)]
    public string Status { get; set; } = "";

    [MaxLength(300)]
    public string? Remarks { get; set; }

    public int ServiceId { get; set; }
    [DeleteBehavior(DeleteBehavior.Restrict)]
    public Service Service { get; set; } = null!;

    public int ResidentId { get; set; }
    [DeleteBehavior(DeleteBehavior.Restrict)]
    [InverseProperty(nameof(User.ServiceRequests))]
    public User Resident { get; set; } = null!;

    public int? TechnicianId { get; set; }
    [DeleteBehavior(DeleteBehavior.Restrict)]
    [InverseProperty(nameof(User.AssignedServiceRequests))]
    public User? Technician { get; set; }

    public List<Invoice> Invoices { get; set; } = [];
}

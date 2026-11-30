using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Models;

// Role: Admin, Resident, Technician, Guard. ResidentType: Owner, Tenant (residents only).
// Status: Pending (not verified / not approved), Active, Inactive.
[Index(nameof(Email), IsUnique = true)]
public class User
{
    public int UserId { get; set; }

    [Required, MaxLength(50)]
    public string Name { get; set; } = "";

    [Required, MaxLength(100), EmailAddress]
    public string Email { get; set; } = "";

    [MaxLength(20)]
    public string? Phone { get; set; }

    [Required, MaxLength(200)]
    public string PasswordHash { get; set; } = "";

    [Required, MaxLength(20)]
    public string Role { get; set; } = "";

    [MaxLength(10)]
    public string? ResidentType { get; set; }

    [Required, MaxLength(20)]
    public string Status { get; set; } = "";

    // Staff (Admin, Technician, Guard) have no unit.
    public int? UnitId { get; set; }
    [DeleteBehavior(DeleteBehavior.Restrict)]
    public Unit? Unit { get; set; }

    public List<Announcement> Announcements { get; set; } = [];
    public List<Message> SentMessages { get; set; } = [];
    public List<Message> ReceivedMessages { get; set; } = [];
    public List<Booking> Bookings { get; set; } = [];
    public List<CommunityPost> CommunityPosts { get; set; } = [];
    public List<Complaint> Complaints { get; set; } = [];
    public List<Complaint> AssignedComplaints { get; set; } = [];
    public List<ServiceRequest> ServiceRequests { get; set; } = [];
    public List<ServiceRequest> AssignedServiceRequests { get; set; } = [];
    public List<ParkingRental> ParkingRentals { get; set; } = [];
    public List<VisitorPass> VisitorPasses { get; set; } = [];
    public List<Invoice> Invoices { get; set; } = [];
}

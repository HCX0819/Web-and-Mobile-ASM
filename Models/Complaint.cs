using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Models;

// Category: Plumbing, Electrical, Cleanliness, ...
// Status: New, Assigned, InProgress, Resolved, Closed, Rejected.
// Category, photo and feedback (rating 1-5) are kept on this one class
// instead of separate ComplaintCategory / ComplaintPhoto / ComplaintFeedback tables.
public class Complaint
{
    public int ComplaintId { get; set; }

    [Required, MaxLength(100)]
    public string Title { get; set; } = "";

    [Required, MaxLength(1000)]
    public string Description { get; set; } = "";

    [Required, MaxLength(50)]
    public string Category { get; set; } = "";

    [MaxLength(100)]
    public string? PhotoFileName { get; set; }

    [Required, MaxLength(20)]
    public string Status { get; set; } = "";

    // Reject reason from the admin, or progress notes from the technician.
    [MaxLength(1000)]
    public string? Remarks { get; set; }

    // Feedback from the resident after the complaint is resolved.
    [Range(1, 5)]
    public int? Rating { get; set; }

    [MaxLength(300)]
    public string? Feedback { get; set; }

    public DateTime CreatedAt { get; set; }

    public int ResidentId { get; set; }
    [DeleteBehavior(DeleteBehavior.Restrict)]
    [InverseProperty(nameof(User.Complaints))]
    public User Resident { get; set; } = null!;

    // Person in charge (technician), set by the admin.
    public int? AssignedToId { get; set; }
    [DeleteBehavior(DeleteBehavior.Restrict)]
    [InverseProperty(nameof(User.AssignedComplaints))]
    public User? AssignedTo { get; set; }
}

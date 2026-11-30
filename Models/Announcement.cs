using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Models;

// Category: General, Maintenance, Event, Emergency.
public class Announcement
{
    public int AnnouncementId { get; set; }

    [Required, MaxLength(100)]
    public string Title { get; set; } = "";

    [Required, MaxLength(2000)]
    public string Content { get; set; } = "";

    [Required, MaxLength(20)]
    public string Category { get; set; } = "";

    public DateTime PublishAt { get; set; }

    public int AuthorId { get; set; }
    [DeleteBehavior(DeleteBehavior.Restrict)]
    [InverseProperty(nameof(User.Announcements))]
    public User Author { get; set; } = null!;
}

using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Models;

// Type: Sell, Giveaway, Request. Status: Open, Closed, Hidden.
public class CommunityPost
{
    public int CommunityPostId { get; set; }

    [Required, MaxLength(20)]
    public string Type { get; set; } = "";

    [Required, MaxLength(100)]
    public string Title { get; set; } = "";

    [Required, MaxLength(1000)]
    public string Description { get; set; } = "";

    // Sell posts only.
    [Precision(10, 2)]
    public decimal? Price { get; set; }

    [MaxLength(100)]
    public string? PhotoFileName { get; set; }

    [Required, MaxLength(20)]
    public string Status { get; set; } = "";

    public DateTime CreatedAt { get; set; }

    public int UserId { get; set; }
    [DeleteBehavior(DeleteBehavior.Restrict)]
    public User User { get; set; } = null!;

    public List<CommunityComment> Comments { get; set; } = [];
}

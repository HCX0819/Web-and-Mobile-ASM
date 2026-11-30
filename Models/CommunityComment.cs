using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Models;

public class CommunityComment
{
    public int CommunityCommentId { get; set; }

    [Required, MaxLength(300)]
    public string Text { get; set; } = "";

    public DateTime CreatedAt { get; set; }

    public int CommunityPostId { get; set; }
    public CommunityPost CommunityPost { get; set; } = null!;

    public int UserId { get; set; }
    [DeleteBehavior(DeleteBehavior.Restrict)]
    public User User { get; set; } = null!;
}

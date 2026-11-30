using System.ComponentModel.DataAnnotations;
using CondoCare.Validation;

namespace CondoCare.ViewModels.Community;

public class CommunityPostVM
{
    public int CommunityPostId { get; set; }

    [Required, RegularExpression("^(Sell|Giveaway|Request)$", ErrorMessage = "Choose Sell, Giveaway or Request.")]
    public string Type { get; set; } = "Sell";

    [Required, MaxLength(100)]
    public string Title { get; set; } = "";

    [Required, MaxLength(1000)]
    public string Description { get; set; } = "";

    // Required and above 0 for Sell posts, empty for the others.
    [RequiredIf(nameof(Type), "Sell", ErrorMessage = "Price is required for a Sell post.")]
    [Range(0.01, 100000, ErrorMessage = "Price must be above RM 0.")]
    [Display(Name = "Price (RM)")]
    public decimal? Price { get; set; }

    [PhotoFile]
    public IFormFile? Photo { get; set; }

    public string? PhotoFileName { get; set; }
    public bool RemovePhoto { get; set; }
}

public class CommentVM
{
    public int CommunityPostId { get; set; }

    [Required(ErrorMessage = "Write a comment first."), StringLength(300, MinimumLength = 1, ErrorMessage = "A comment must be 1 to 300 characters.")]
    [Display(Name = "Comment")]
    public string Text { get; set; } = "";
}

public class PostDetailsVM
{
    public Models.CommunityPost Post { get; set; } = null!;
    public CommentVM Comment { get; set; } = new();
}

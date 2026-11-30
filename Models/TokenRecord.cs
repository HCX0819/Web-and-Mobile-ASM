using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Models;

// Purpose: Activation, ResetPassword. Single use, with expiry (BR-03).
[Index(nameof(Token), IsUnique = true)]
public class TokenRecord
{
    public int TokenRecordId { get; set; }

    [Required, MaxLength(100)]
    public string Token { get; set; } = "";

    [Required, MaxLength(20)]
    public string Purpose { get; set; } = "";

    public DateTime Expiry { get; set; }
    public bool IsUsed { get; set; }

    public int UserId { get; set; }
    [DeleteBehavior(DeleteBehavior.Restrict)]
    public User User { get; set; } = null!;
}

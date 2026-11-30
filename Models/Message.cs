using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Models;

public class Message
{
    public int MessageId { get; set; }

    [Required, MaxLength(1000)]
    public string Body { get; set; } = "";

    public DateTime SentAt { get; set; }

    public int SenderId { get; set; }
    [DeleteBehavior(DeleteBehavior.Restrict)]
    [InverseProperty(nameof(User.SentMessages))]
    public User Sender { get; set; } = null!;

    public int ReceiverId { get; set; }
    [DeleteBehavior(DeleteBehavior.Restrict)]
    [InverseProperty(nameof(User.ReceivedMessages))]
    public User Receiver { get; set; } = null!;
}

using System.ComponentModel.DataAnnotations;
using CondoCare.Models;
using CondoCare.Services;

namespace CondoCare.ViewModels.Messaging;

public class MessageVM
{
    [Required(ErrorMessage = "Choose who to send the message to.")]
    [Display(Name = "To")]
    public int? ReceiverId { get; set; }

    [Required, StringLength(1000, MinimumLength = 1, ErrorMessage = "A message must be 1 to 1000 characters.")]
    [Display(Name = "Message")]
    public string Body { get; set; } = "";
}

public class InboxVM
{
    public List<ConversationSummary> Conversations { get; set; } = [];
    public List<ContactVM> Contacts { get; set; } = [];
}

public record ContactVM(int UserId, string Name, string Role, string? Unit);

public class ChatVM
{
    public User Other { get; set; } = null!;
    public List<Message> Messages { get; set; } = [];
    public MessageVM Form { get; set; } = new();
}

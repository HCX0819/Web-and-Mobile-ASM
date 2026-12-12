using CondoCare.Models;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Services;

public record ConversationSummary(int OtherUserId, string OtherName, string OtherRole, string? OtherUnit, string LastBody, DateTime LastSentAt, bool LastFromMe);

// Messaging rules (FR-3.4 to FR-3.6, BR-20) shared by the controller and the SignalR chat hub.
public class MessageService(CondoCareContext db)
{
    // Residents may message the admin or other approved residents. The admin may message residents.
    // Nobody may message themselves, and both users must be Active.
    public async Task<string?> CheckCanMessageAsync(int senderId, int receiverId)
    {
        if (senderId == receiverId) return "You cannot message yourself.";

        var users = await db.Users.Where(u => u.UserId == senderId || u.UserId == receiverId)
            .Select(u => new { u.UserId, u.Role, u.Status }).ToListAsync();
        var sender = users.FirstOrDefault(u => u.UserId == senderId);
        var receiver = users.FirstOrDefault(u => u.UserId == receiverId);

        if (sender == null || receiver == null || receiver.Status != "Active" || sender.Status != "Active")
            return "This user is not available for chat.";

        bool allowed = sender.Role switch
        {
            Roles.Resident => receiver.Role is Roles.Admin or Roles.Resident,
            Roles.Admin => receiver.Role is Roles.Resident or Roles.Admin,
            _ => false
        };
        return allowed ? null : "You are not allowed to message this user.";
    }

    public async Task<Message> SendAsync(int senderId, int receiverId, string body)
    {
        var message = new Message { SenderId = senderId, ReceiverId = receiverId, Body = body.Trim(), SentAt = DateTime.Now };
        db.Messages.Add(message);
        await db.SaveChangesAsync();
        return message;
    }

    // Only the sender may delete (unsend) a message; it disappears for both people.
    // Returns the deleted message, or null when it does not exist or belongs to someone else.
    public async Task<Message?> DeleteAsync(int messageId, int userId)
    {
        var message = await db.Messages.FirstOrDefaultAsync(m => m.MessageId == messageId && m.SenderId == userId);
        if (message == null) return null;
        db.Messages.Remove(message);
        await db.SaveChangesAsync();
        return message;
    }

    // Inbox: one row per conversation with the latest message, newest first (FR-3.6).
    public async Task<List<ConversationSummary>> GetConversationsAsync(int userId)
    {
        var messages = await db.Messages
            .Where(m => m.SenderId == userId || m.ReceiverId == userId)
            .OrderByDescending(m => m.SentAt)
            .Select(m => new { m.SenderId, m.ReceiverId, m.Body, m.SentAt })
            .ToListAsync();

        var latest = messages
            .GroupBy(m => m.SenderId == userId ? m.ReceiverId : m.SenderId)
            .Select(g => new { OtherId = g.Key, Last = g.First() })
            .ToList();

        var ids = latest.Select(l => l.OtherId).ToList();
        var others = await db.Users.Where(u => ids.Contains(u.UserId))
            .Select(u => new { u.UserId, u.Name, u.Role, Unit = u.Unit != null ? u.Unit.UnitNo : null })
            .ToDictionaryAsync(u => u.UserId);

        return [.. latest
            .Where(l => others.ContainsKey(l.OtherId))
            .Select(l => new ConversationSummary(l.OtherId, others[l.OtherId].Name, others[l.OtherId].Role, others[l.OtherId].Unit,
                l.Last.Body, l.Last.SentAt, l.Last.SenderId == userId))];
    }
}

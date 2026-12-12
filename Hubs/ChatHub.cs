using CondoCare.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace CondoCare.Hubs;

// AF-4: real-time chat. Messages are saved first, then delivered only to the sender and the receiver.
[Authorize]
public class ChatHub(MessageService messages) : Hub
{
    public async Task SendMessage(int receiverId, string body)
    {
        int senderId = Context.User!.GetUserId();
        body = (body ?? "").Trim();
        if (body.Length is < 1 or > 1000)
            throw new HubException("A message must be 1 to 1000 characters.");

        string? error = await messages.CheckCanMessageAsync(senderId, receiverId);
        if (error != null) throw new HubException(error);

        var message = await messages.SendAsync(senderId, receiverId, body);
        var payload = new
        {
            id = message.MessageId,
            senderId,
            receiverId,
            senderName = Context.User!.Identity!.Name,
            body = message.Body,
            sentAt = message.SentAt.ToString("dd MMM yyyy, h:mm tt")
        };

        // Clients encode the text before showing it.
        await Clients.Users(senderId.ToString(), receiverId.ToString()).SendAsync("message", payload);
    }

    // Only the sender can delete a message; both people see it disappear.
    public async Task DeleteMessage(int messageId)
    {
        var message = await messages.DeleteAsync(messageId, Context.User!.GetUserId())
            ?? throw new HubException("You can only delete your own messages.");
        await Clients.Users(message.SenderId.ToString(), message.ReceiverId.ToString()).SendAsync("messageDeleted", new
        {
            id = message.MessageId,
            senderId = message.SenderId,
            receiverId = message.ReceiverId
        });
    }

    public Task Typing(int receiverId) =>
        Clients.User(receiverId.ToString()).SendAsync("typing", Context.User!.GetUserId());
}

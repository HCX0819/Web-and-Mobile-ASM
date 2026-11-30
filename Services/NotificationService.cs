using CondoCare.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace CondoCare.Services;

// AF-10: pushes a toast with sound to the browser of a user or of all admins.
public class NotificationService(IHubContext<NotificationHub> hub)
{
    public Task ToUserAsync(int userId, string title, string text, string? url = null) =>
        hub.Clients.User(userId.ToString()).SendAsync("notify", new { title, text, url });

    public Task ToAdminsAsync(string title, string text, string? url = null) =>
        hub.Clients.Group(NotificationHub.AdminGroup).SendAsync("notify", new { title, text, url });
}

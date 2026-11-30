using CondoCare.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace CondoCare.Hubs;

// AF-10: real-time status notifications. Each user receives messages on their own user ID
// (SignalR maps it from the NameIdentifier claim), and admins also join the "Admins" group.
[Authorize]
public class NotificationHub : Hub
{
    public const string AdminGroup = "Admins";

    public override async Task OnConnectedAsync()
    {
        if (Context.User?.IsInRole(Roles.Admin) == true)
            await Groups.AddToGroupAsync(Context.ConnectionId, AdminGroup);
        await base.OnConnectedAsync();
    }
}

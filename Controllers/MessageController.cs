using CondoCare.Hubs;
using CondoCare.Models;
using CondoCare.Services;
using CondoCare.ViewModels.Messaging;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Controllers;

// Module 3: Messaging (PIC: Gan). Resident-to-admin and resident-to-resident chat (FR-3.4 to FR-3.6).
// Real-time delivery uses ChatHub (AF-4); the form post below is the fallback without JavaScript.
[Authorize(Roles = Roles.Admin + "," + Roles.Resident)]
public class MessageController(CondoCareContext db, MessageService messages, IHubContext<ChatHub> chatHub) : BaseController
{
    public async Task<IActionResult> Index()
    {
        int me = CurrentUserId;
        var contacts = db.Users.Where(u => u.UserId != me && u.Status == "Active");
        contacts = User.IsInRole(Roles.Admin)
            ? contacts.Where(u => u.Role == Roles.Resident)
            : contacts.Where(u => u.Role == Roles.Admin || u.Role == Roles.Resident);

        return View(new InboxVM
        {
            Conversations = await messages.GetConversationsAsync(me),
            Contacts = await contacts.OrderBy(u => u.Role).ThenBy(u => u.Name)
                .Select(u => new ContactVM(u.UserId, u.Name, u.Role, u.Unit != null ? u.Unit.UnitNo : null)).ToListAsync()
        });
    }

    // Only the two people in a conversation can see it (FR-3.5).
    public async Task<IActionResult> Chat(int id)
    {
        int me = CurrentUserId;
        string? error = await messages.CheckCanMessageAsync(me, id);
        bool hasHistory = await db.Messages.AnyAsync(m => (m.SenderId == me && m.ReceiverId == id) || (m.SenderId == id && m.ReceiverId == me));
        if (error != null && !hasHistory)
        {
            Error(error);
            return RedirectToAction(nameof(Index));
        }

        var other = await db.Users.Include(u => u.Unit).FirstOrDefaultAsync(u => u.UserId == id);
        if (other == null) return NotFound();

        ViewBag.CanSend = error == null;
        return View(new ChatVM
        {
            Other = other,
            Form = new MessageVM { ReceiverId = id },
            Messages = await db.Messages
                .Where(m => (m.SenderId == me && m.ReceiverId == id) || (m.SenderId == id && m.ReceiverId == me))
                .OrderBy(m => m.SentAt).ToListAsync()
        });
    }

    [HttpPost]
    public async Task<IActionResult> Send(MessageVM vm)
    {
        int me = CurrentUserId;
        if (!ModelState.IsValid)
        {
            Error(ModelState.Values.SelectMany(v => v.Errors).First().ErrorMessage);
            return vm.ReceiverId is int rid ? RedirectToAction(nameof(Chat), new { id = rid }) : RedirectToAction(nameof(Index));
        }

        string? error = await messages.CheckCanMessageAsync(me, vm.ReceiverId!.Value);
        if (error != null)
        {
            Error(error);
            return RedirectToAction(nameof(Index));
        }

        var m = await messages.SendAsync(me, vm.ReceiverId.Value, vm.Body);
        await chatHub.Clients.User(vm.ReceiverId.Value.ToString()).SendAsync("message", new
        {
            id = m.MessageId, senderId = me, receiverId = m.ReceiverId, senderName = User.Identity!.Name,
            body = m.Body, sentAt = m.SentAt.ToString("dd MMM yyyy, h:mm tt")
        });
        return RedirectToAction(nameof(Chat), new { id = vm.ReceiverId });
    }

    // Fallback for deleting without SignalR; ChatHub.DeleteMessage does the same in real time.
    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var m = await messages.DeleteAsync(id, CurrentUserId);
        if (m == null) return NotFound();
        await chatHub.Clients.Users(m.SenderId.ToString(), m.ReceiverId.ToString())
            .SendAsync("messageDeleted", new { id = m.MessageId, senderId = m.SenderId, receiverId = m.ReceiverId });
        Success("Message deleted.");
        return RedirectToAction(nameof(Chat), new { id = m.ReceiverId });
    }
}

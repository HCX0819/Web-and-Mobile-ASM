using CondoCare.Models;
using CondoCare.Services;
using CondoCare.ViewModels.Complaint;
using CondoCare.ViewModels.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Controllers;

// Module 7: Complaints (PIC: Teo). Status flow New > Assigned > In Progress > Resolved > Closed, or Rejected (FR-7.5).
public class ComplaintController(CondoCareContext db, UploadService uploads, NotificationService notify) : BaseController
{
    private const string PhotoFolder = "complaints";

    // ---------- Resident (FR-7.1, FR-7.2, FR-7.6) ----------

    [Authorize(Roles = Roles.Resident)]
    public async Task<IActionResult> Mine(string? status, int page = 1)
    {
        var query = db.Complaints.Where(c => c.ResidentId == CurrentUserId);
        if (!string.IsNullOrEmpty(status)) query = query.Where(c => c.Status == status);
        ViewBag.Status = status;
        return View(await PagedList<Complaint>.CreateAsync(query.OrderByDescending(c => c.CreatedAt), page));
    }

    [Authorize(Roles = Roles.Resident)]
    public IActionResult Create() => View(new ComplaintVM());

    [Authorize(Roles = Roles.Resident), HttpPost]
    public async Task<IActionResult> Create(ComplaintVM vm)
    {
        if (!Lists.ComplaintCategories.Contains(vm.Category)) ModelState.AddModelError(nameof(vm.Category), "Choose a category from the list.");
        if (!ModelState.IsValid) return View(vm);

        var c = new Complaint
        {
            Category = vm.Category, Title = vm.Title.Trim(), Description = vm.Description.Trim(), Status = ComplaintStatus.New,
            CreatedAt = DateTime.Now, ResidentId = CurrentUserId,
            PhotoFileName = vm.Photo != null ? await uploads.SaveAsync(vm.Photo, PhotoFolder) : null
        };
        db.Complaints.Add(c);
        await db.SaveChangesAsync();
        await notify.ToAdminsAsync("New complaint", $"{c.Category}: {c.Title}", "/Complaint/Details/" + c.ComplaintId);
        Success($"Complaint C{c.ComplaintId:D5} submitted. You can follow its progress here.");
        return RedirectToAction(nameof(Details), new { id = c.ComplaintId });
    }

    // Resident sees own complaints, technician sees assigned complaints, admin sees all (FR-1.7, BR-13).
    public async Task<IActionResult> Details(int id)
    {
        var c = await db.Complaints.Include(x => x.Resident).ThenInclude(u => u.Unit).Include(x => x.AssignedTo)
            .FirstOrDefaultAsync(x => x.ComplaintId == id);
        if (c == null) return NotFound();
        int me = CurrentUserId;
        bool allowed = User.IsInRole(Roles.Admin)
            || (User.IsInRole(Roles.Resident) && c.ResidentId == me)
            || (User.IsInRole(Roles.Technician) && c.AssignedToId == me);
        if (!allowed) return NotFound();

        if (User.IsInRole(Roles.Admin))
            ViewBag.Technicians = new SelectList(await db.Users.Where(u => u.Role == Roles.Technician && u.Status == "Active").OrderBy(u => u.Name).ToListAsync(), "UserId", "Name", c.AssignedToId);
        return View(c);
    }

    [Authorize(Roles = Roles.Resident), HttpPost]
    public async Task<IActionResult> Feedback(FeedbackVM vm)
    {
        // Only on a resolved complaint raised by the same resident.
        var c = await db.Complaints.FirstOrDefaultAsync(x => x.ComplaintId == vm.ComplaintId && x.ResidentId == CurrentUserId);
        if (c == null) return NotFound();
        if (c.Status != ComplaintStatus.Resolved) { Error("Feedback can be given only on a resolved complaint."); return RedirectToAction(nameof(Details), new { id = c.ComplaintId }); }
        if (!ModelState.IsValid) { Error("Please choose a rating from 1 to 5 (comment up to 300 characters)."); return RedirectToAction(nameof(Details), new { id = c.ComplaintId }); }

        c.Rating = vm.Rating;
        c.Feedback = string.IsNullOrWhiteSpace(vm.Feedback) ? null : vm.Feedback.Trim();
        c.Status = ComplaintStatus.Closed;
        await db.SaveChangesAsync();
        await notify.ToAdminsAsync("Complaint closed", $"C{c.ComplaintId:D5} rated {c.Rating}/5", "/Complaint/Details/" + c.ComplaintId);
        Success("Thank you for your feedback. The complaint is now closed.");
        return RedirectToAction(nameof(Details), new { id = c.ComplaintId });
    }

    // Resident reopens a resolved complaint when the problem is not fixed.
    [Authorize(Roles = Roles.Resident), HttpPost]
    public async Task<IActionResult> Reopen(int id)
    {
        var c = await db.Complaints.FirstOrDefaultAsync(x => x.ComplaintId == id && x.ResidentId == CurrentUserId);
        if (c == null) return NotFound();
        if (!StatusFlow.CanMoveComplaint(c.Status, ComplaintStatus.InProgress)) { Error("Only a resolved complaint can be reopened."); return RedirectToAction(nameof(Details), new { id }); }
        c.Status = ComplaintStatus.InProgress;
        c.Remarks = "Reopened by the resident: the problem is not fixed yet.";
        await db.SaveChangesAsync();
        if (c.AssignedToId is int tech) await notify.ToUserAsync(tech, "Complaint reopened", c.Title, "/Work/Complaint/" + id);
        await notify.ToAdminsAsync("Complaint reopened", c.Title, "/Complaint/Details/" + id);
        Success("The complaint has been reopened.");
        return RedirectToAction(nameof(Details), new { id });
    }

    // ---------- Admin (FR-7.3) ----------

    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Admin(string? category, string? status, string? search, int? technicianId, int page = 1)
    {
        var query = db.Complaints.Include(c => c.Resident).ThenInclude(u => u.Unit).Include(c => c.AssignedTo).AsQueryable();
        if (!string.IsNullOrEmpty(category)) query = query.Where(c => c.Category == category);
        if (status == "Open") query = query.Where(c => ComplaintStatus.Open.Contains(c.Status));
        else if (!string.IsNullOrEmpty(status)) query = query.Where(c => c.Status == status);
        if (technicianId != null) query = query.Where(c => c.AssignedToId == technicianId);
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(c => c.Title.Contains(search) || c.Description.Contains(search) || c.Resident.Name.Contains(search));

        ViewBag.Category = category; ViewBag.Status = status; ViewBag.Search = search;
        ViewBag.Technicians = new SelectList(await db.Users.Where(u => u.Role == Roles.Technician).OrderBy(u => u.Name).ToListAsync(), "UserId", "Name", technicianId);
        return View(await PagedList<Complaint>.CreateAsync(query.OrderByDescending(c => c.CreatedAt), page, 15));
    }

    [Authorize(Roles = Roles.Admin), HttpPost]
    public async Task<IActionResult> Assign(AssignVM vm)
    {
        var c = await db.Complaints.FindAsync(vm.Id);
        if (c == null) return NotFound();
        var tech = await db.Users.FirstOrDefaultAsync(u => u.UserId == vm.TechnicianId && u.Role == Roles.Technician && u.Status == "Active");
        if (!ModelState.IsValid || tech == null) { Error("Choose an active technician."); return RedirectToAction(nameof(Details), new { id = vm.Id }); }

        // Assign a new complaint, or reassign one that is still being worked on.
        bool reassign = c.Status is ComplaintStatus.Assigned or ComplaintStatus.InProgress;
        if (!reassign && !StatusFlow.CanMoveComplaint(c.Status, ComplaintStatus.Assigned))
        {
            Error("This complaint can no longer be assigned.");
            return RedirectToAction(nameof(Details), new { id = vm.Id });
        }

        c.AssignedToId = tech.UserId;
        if (!reassign) c.Status = ComplaintStatus.Assigned;
        if (!string.IsNullOrWhiteSpace(vm.Remarks)) c.Remarks = vm.Remarks.Trim();
        await db.SaveChangesAsync();

        await notify.ToUserAsync(tech.UserId, "New job assigned", $"Complaint: {c.Title}", "/Work/Complaint/" + c.ComplaintId);
        await notify.ToUserAsync(c.ResidentId, "Complaint update", $"\"{c.Title}\" was assigned to {tech.Name}.", "/Complaint/Details/" + c.ComplaintId);
        Success($"Complaint assigned to {tech.Name}.");
        return RedirectToAction(nameof(Details), new { id = vm.Id });
    }

    // Admin rejects (with a reason) or closes a complaint.
    [Authorize(Roles = Roles.Admin), HttpPost]
    public async Task<IActionResult> UpdateStatus(ComplaintUpdateVM vm)
    {
        var c = await db.Complaints.FindAsync(vm.ComplaintId);
        if (c == null) return NotFound();
        if (vm.Status is not (ComplaintStatus.Rejected or ComplaintStatus.Closed) || !StatusFlow.CanMoveComplaint(c.Status, vm.Status))
        {
            Error($"This complaint is {StatusFlow.Label(c.Status).ToLower()} and cannot be moved to {StatusFlow.Label(vm.Status).ToLower()}.");
            return RedirectToAction(nameof(Details), new { id = c.ComplaintId });
        }
        if (!ModelState.IsValid) { Error("Please give the reason for rejecting (up to 1000 characters)."); return RedirectToAction(nameof(Details), new { id = c.ComplaintId }); }

        c.Status = vm.Status;
        if (!string.IsNullOrWhiteSpace(vm.Remarks)) c.Remarks = vm.Remarks.Trim();
        await db.SaveChangesAsync();
        await notify.ToUserAsync(c.ResidentId, "Complaint update", $"\"{c.Title}\" is now {StatusFlow.Label(c.Status).ToLower()}.", "/Complaint/Details/" + c.ComplaintId);
        Success($"Complaint marked as {StatusFlow.Label(c.Status).ToLower()}.");
        return RedirectToAction(nameof(Details), new { id = c.ComplaintId });
    }
}

using CondoCare.Models;
using CondoCare.Services;
using CondoCare.ViewModels.Complaint;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Controllers;

// Module 7: Technician work list (PIC: Teo). A technician sees only jobs assigned to them (FR-7.4, BR-13).
[Authorize(Roles = Roles.Technician)]
public class WorkController(CondoCareContext db, NotificationService notify) : BaseController
{
    // Statuses a technician may set.
    private static readonly string[] TechComplaintStatuses = [ComplaintStatus.InProgress, ComplaintStatus.Resolved];
    private static readonly string[] TechServiceStatuses = [ServiceRequestStatus.InProgress, ServiceRequestStatus.Completed];

    public async Task<IActionResult> Index(bool showDone = false)
    {
        int me = CurrentUserId;
        var complaints = db.Complaints.Include(c => c.Resident).ThenInclude(u => u.Unit).Where(c => c.AssignedToId == me);
        var requests = db.ServiceRequests.Include(r => r.Service).Include(r => r.Resident).ThenInclude(u => u.Unit).Where(r => r.TechnicianId == me);
        if (!showDone)
        {
            complaints = complaints.Where(c => c.Status == ComplaintStatus.Assigned || c.Status == ComplaintStatus.InProgress);
            requests = requests.Where(r => r.Status == ServiceRequestStatus.Confirmed || r.Status == ServiceRequestStatus.InProgress);
        }
        ViewBag.ShowDone = showDone;
        ViewBag.Complaints = await complaints.OrderBy(c => c.CreatedAt).ToListAsync();
        ViewBag.Requests = await requests.OrderBy(r => r.PreferredDate).ThenBy(r => r.PreferredTime).ToListAsync();
        return View();
    }

    // ---------- Complaint update ----------

    private Task<Complaint?> MyComplaintAsync(int id) => db.Complaints.Include(c => c.Resident).ThenInclude(u => u.Unit)
        .FirstOrDefaultAsync(c => c.ComplaintId == id && c.AssignedToId == CurrentUserId);

    public async Task<IActionResult> Complaint(int id)
    {
        var c = await MyComplaintAsync(id);
        if (c == null) return NotFound();
        ViewBag.Complaint = c;
        ViewBag.Next = StatusFlow.NextComplaintStatuses(c.Status).Intersect(TechComplaintStatuses).ToArray();
        return View(new ComplaintUpdateVM { ComplaintId = id, Remarks = c.Remarks });
    }

    [HttpPost]
    public async Task<IActionResult> Complaint(int id, ComplaintUpdateVM vm)
    {
        var c = await MyComplaintAsync(id);
        if (c == null) return NotFound();
        vm.ComplaintId = id;

        bool sameStatus = vm.Status == c.Status;
        if (!sameStatus && (!TechComplaintStatuses.Contains(vm.Status) || !StatusFlow.CanMoveComplaint(c.Status, vm.Status)))
            ModelState.AddModelError(nameof(vm.Status), $"This complaint is {StatusFlow.Label(c.Status).ToLower()} and cannot be moved to {StatusFlow.Label(vm.Status).ToLower()}.");
        if (sameStatus && !(c.Status is ComplaintStatus.Assigned or ComplaintStatus.InProgress))
            ModelState.AddModelError(nameof(vm.Status), "This job is finished and can no longer be updated.");
        if (!ModelState.IsValid)
        {
            ViewBag.Complaint = c;
            ViewBag.Next = StatusFlow.NextComplaintStatuses(c.Status).Intersect(TechComplaintStatuses).ToArray();
            return View(vm);
        }

        c.Status = vm.Status;
        // A new remark replaces the previous one (FR-7.4).
        c.Remarks = string.IsNullOrWhiteSpace(vm.Remarks) ? c.Remarks : vm.Remarks.Trim();
        await db.SaveChangesAsync();

        string text = c.Status == ComplaintStatus.Resolved
            ? $"\"{c.Title}\" is resolved. Please give your feedback."
            : $"\"{c.Title}\" is {StatusFlow.Label(c.Status).ToLower()}: {c.Remarks}";
        await notify.ToUserAsync(c.ResidentId, "Complaint update", text, "/Complaint/Details/" + c.ComplaintId);
        await notify.ToAdminsAsync("Complaint update", $"C{c.ComplaintId:D5} is now {StatusFlow.Label(c.Status).ToLower()}", "/Complaint/Details/" + c.ComplaintId);
        Success("Job updated. The resident has been notified.");
        return RedirectToAction(nameof(Index));
    }

    // ---------- Service request update ----------

    private Task<ServiceRequest?> MyRequestAsync(int id) => db.ServiceRequests.Include(r => r.Service).Include(r => r.Resident).ThenInclude(u => u.Unit)
        .FirstOrDefaultAsync(r => r.ServiceRequestId == id && r.TechnicianId == CurrentUserId);

    public async Task<IActionResult> Service(int id)
    {
        var r = await MyRequestAsync(id);
        if (r == null) return NotFound();
        ViewBag.Request = r;
        ViewBag.Next = StatusFlow.NextServiceRequestStatuses(r.Status).Intersect(TechServiceStatuses).ToArray();
        return View(new RequestUpdateVM { ServiceRequestId = id, Remarks = r.Remarks });
    }

    [HttpPost]
    public async Task<IActionResult> Service(int id, RequestUpdateVM vm)
    {
        var r = await MyRequestAsync(id);
        if (r == null) return NotFound();
        vm.ServiceRequestId = id;

        if (!TechServiceStatuses.Contains(vm.Status) || !StatusFlow.CanMoveServiceRequest(r.Status, vm.Status))
            ModelState.AddModelError(nameof(vm.Status), $"This request is {StatusFlow.Label(r.Status).ToLower()} and cannot be moved to {StatusFlow.Label(vm.Status).ToLower()}.");
        if (!ModelState.IsValid)
        {
            ViewBag.Request = r;
            ViewBag.Next = StatusFlow.NextServiceRequestStatuses(r.Status).Intersect(TechServiceStatuses).ToArray();
            return View(vm);
        }

        r.Status = vm.Status;
        if (!string.IsNullOrWhiteSpace(vm.Remarks)) r.Remarks = vm.Remarks.Trim();
        await db.SaveChangesAsync();
        await notify.ToUserAsync(r.ResidentId, "Service update", $"{r.Service.Name} is now {StatusFlow.Label(r.Status).ToLower()}.", "/Service/Details/" + r.ServiceRequestId);
        await notify.ToAdminsAsync("Service update", $"S{r.ServiceRequestId:D5} is now {StatusFlow.Label(r.Status).ToLower()}", "/Service/Details/" + r.ServiceRequestId);
        Success("Job updated. The resident has been notified.");
        return RedirectToAction(nameof(Index));
    }
}

using CondoCare.Models;
using CondoCare.Services;
using CondoCare.ViewModels.Complaint;
using CondoCare.ViewModels.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Controllers;

// Module 7: Maintenance and service requests (PIC: Teo).
// Flow: Requested > Confirmed (technician assigned, invoice issued) > In Progress > Completed, or Cancelled.
public class ServiceController(CondoCareContext db, InvoiceService invoices, NotificationService notify) : BaseController
{
    // ---------- Resident (FR-7.9) ----------

    [Authorize(Roles = Roles.Resident)]
    public async Task<IActionResult> Catalog() =>
        View(await db.Services.Where(s => s.IsActive).OrderBy(s => s.Name).ToListAsync());

    private async Task LoadServicesAsync(int? selected) =>
        ViewBag.Services = new SelectList(await db.Services.Where(s => s.IsActive).OrderBy(s => s.Name)
            .Select(s => new { s.ServiceId, Text = s.Name + (s.Fee > 0 ? $" (RM {s.Fee:N2})" : " (free)") }).ToListAsync(), "ServiceId", "Text", selected);

    [Authorize(Roles = Roles.Resident)]
    [ActionName("Request")]
    public async Task<IActionResult> RequestForm(int? id)
    {
        await LoadServicesAsync(id);
        return View(new ServiceRequestVM { ServiceId = id, PreferredDate = DateOnly.FromDateTime(DateTime.Now.AddDays(1)), PreferredTime = new TimeOnly(10, 0) });
    }

    [Authorize(Roles = Roles.Resident), HttpPost, ActionName("Request")]
    public async Task<IActionResult> RequestPost(ServiceRequestVM vm)
    {
        var service = await db.Services.FirstOrDefaultAsync(s => s.ServiceId == vm.ServiceId && s.IsActive);
        if (service == null) ModelState.AddModelError(nameof(vm.ServiceId), "Choose an available service.");
        if (!ModelState.IsValid)
        {
            await LoadServicesAsync(vm.ServiceId);
            return View("Request", vm);
        }

        var r = new ServiceRequest
        {
            ServiceId = service!.ServiceId, ResidentId = CurrentUserId, PreferredDate = vm.PreferredDate!.Value,
            PreferredTime = vm.PreferredTime!.Value, Remarks = string.IsNullOrWhiteSpace(vm.Remarks) ? null : vm.Remarks.Trim(),
            Status = ServiceRequestStatus.Requested
        };
        db.ServiceRequests.Add(r);
        await db.SaveChangesAsync();
        await notify.ToAdminsAsync("New service request", $"{service.Name} on {r.PreferredDate:dd MMM}", "/Service/Details/" + r.ServiceRequestId);
        Success($"Your request for {service.Name} has been sent. The office will confirm it.");
        return RedirectToAction(nameof(Mine));
    }

    [Authorize(Roles = Roles.Resident)]
    public async Task<IActionResult> Mine(int page = 1) =>
        View(await PagedList<ServiceRequest>.CreateAsync(db.ServiceRequests.Include(r => r.Service).Include(r => r.Technician)
            .Where(r => r.ResidentId == CurrentUserId).OrderByDescending(r => r.PreferredDate), page));

    // Resident (own), technician (assigned) or admin.
    public async Task<IActionResult> Details(int id)
    {
        var r = await db.ServiceRequests.Include(x => x.Service).Include(x => x.Technician)
            .Include(x => x.Resident).ThenInclude(u => u.Unit).Include(x => x.Invoices)
            .FirstOrDefaultAsync(x => x.ServiceRequestId == id);
        if (r == null) return NotFound();
        int me = CurrentUserId;
        bool allowed = User.IsInRole(Roles.Admin) || (User.IsInRole(Roles.Resident) && r.ResidentId == me) || (User.IsInRole(Roles.Technician) && r.TechnicianId == me);
        if (!allowed) return NotFound();

        if (User.IsInRole(Roles.Admin))
            ViewBag.Technicians = new SelectList(await db.Users.Where(u => u.Role == Roles.Technician && u.Status == "Active").OrderBy(u => u.Name).ToListAsync(), "UserId", "Name", r.TechnicianId);
        return View(r);
    }

    [Authorize(Roles = Roles.Resident + "," + Roles.Admin), HttpPost]
    public async Task<IActionResult> Cancel(int id)
    {
        bool admin = User.IsInRole(Roles.Admin);
        var r = await db.ServiceRequests.Include(x => x.Service).FirstOrDefaultAsync(x => x.ServiceRequestId == id && (admin || x.ResidentId == CurrentUserId));
        if (r == null) return NotFound();
        // Residents can cancel only before confirmation; the admin can also cancel a confirmed request.
        bool allowed = StatusFlow.CanMoveServiceRequest(r.Status, ServiceRequestStatus.Cancelled) && (admin || r.Status == ServiceRequestStatus.Requested);
        if (!allowed) { Error("This request can no longer be cancelled. Please contact the management office."); return RedirectToAction(nameof(Details), new { id }); }

        r.Status = ServiceRequestStatus.Cancelled;
        await db.SaveChangesAsync();
        await invoices.CancelOutstandingAsync(serviceRequestId: r.ServiceRequestId);
        if (admin) await notify.ToUserAsync(r.ResidentId, "Service request cancelled", r.Service.Name, "/Service/Details/" + id);
        if (r.TechnicianId is int t) await notify.ToUserAsync(t, "Job cancelled", r.Service.Name, "/Work");
        Success("Service request cancelled.");
        return RedirectToAction(nameof(Details), new { id });
    }

    // ---------- Admin: service catalog (FR-7.8) ----------

    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Manage() =>
        View(await db.Services.Include(s => s.ServiceRequests).OrderBy(s => s.Name).ToListAsync());

    [Authorize(Roles = Roles.Admin)]
    public IActionResult Create() => View("Edit", new ServiceVM());

    private async Task ValidateServiceAsync(ServiceVM vm)
    {
        if (await db.Services.AnyAsync(s => s.Name == vm.Name.Trim() && s.ServiceId != vm.ServiceId))
            ModelState.AddModelError(nameof(vm.Name), "Another service already has this name.");
    }

    [Authorize(Roles = Roles.Admin), HttpPost]
    public async Task<IActionResult> Create(ServiceVM vm)
    {
        if (ModelState.IsValid) await ValidateServiceAsync(vm);
        if (!ModelState.IsValid) return View("Edit", vm);
        db.Services.Add(new Service { Name = vm.Name.Trim(), Description = vm.Description?.Trim(), Fee = vm.Fee!.Value, IsActive = vm.IsActive });
        await db.SaveChangesAsync();
        Success($"Service {vm.Name} added.");
        return RedirectToAction(nameof(Manage));
    }

    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Edit(int id)
    {
        var s = await db.Services.FindAsync(id);
        if (s == null) return NotFound();
        return View(new ServiceVM { ServiceId = s.ServiceId, Name = s.Name, Description = s.Description, Fee = s.Fee, IsActive = s.IsActive });
    }

    [Authorize(Roles = Roles.Admin), HttpPost]
    public async Task<IActionResult> Edit(int id, ServiceVM vm)
    {
        var s = await db.Services.FindAsync(id);
        if (s == null) return NotFound();
        vm.ServiceId = id;
        if (ModelState.IsValid) await ValidateServiceAsync(vm);
        if (!ModelState.IsValid) return View(vm);
        s.Name = vm.Name.Trim(); s.Description = vm.Description?.Trim(); s.Fee = vm.Fee!.Value; s.IsActive = vm.IsActive;
        await db.SaveChangesAsync();
        Success($"Service {s.Name} updated.");
        return RedirectToAction(nameof(Manage));
    }

    [Authorize(Roles = Roles.Admin), HttpPost]
    public async Task<IActionResult> Toggle(int id)
    {
        var s = await db.Services.FindAsync(id);
        if (s == null) return NotFound();
        s.IsActive = !s.IsActive;
        await db.SaveChangesAsync();
        Success($"{s.Name} is now {(s.IsActive ? "active" : "inactive")}.");
        return RedirectToAction(nameof(Manage));
    }

    // ---------- Admin: requests ----------

    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Requests(string? status, int? serviceId, string? search, int page = 1)
    {
        var query = db.ServiceRequests.Include(r => r.Service).Include(r => r.Resident).ThenInclude(u => u.Unit).Include(r => r.Technician).AsQueryable();
        if (!string.IsNullOrEmpty(status)) query = query.Where(r => r.Status == status);
        if (serviceId != null) query = query.Where(r => r.ServiceId == serviceId);
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(r => r.Resident.Name.Contains(search) || (r.Resident.Unit != null && r.Resident.Unit.UnitNo.Contains(search)));
        ViewBag.Status = status; ViewBag.Search = search;
        ViewBag.ServiceList = new SelectList(await db.Services.OrderBy(s => s.Name).ToListAsync(), "ServiceId", "Name", serviceId);
        return View(await PagedList<ServiceRequest>.CreateAsync(query.OrderBy(r => r.Status == ServiceRequestStatus.Requested ? 0 : 1).ThenByDescending(r => r.PreferredDate), page, 15));
    }

    // Confirm and assign a technician. A service with a fee creates an invoice (FR-7.10).
    [Authorize(Roles = Roles.Admin), HttpPost]
    public async Task<IActionResult> Confirm(AssignVM vm)
    {
        var r = await db.ServiceRequests.Include(x => x.Service).Include(x => x.Resident).FirstOrDefaultAsync(x => x.ServiceRequestId == vm.Id);
        if (r == null) return NotFound();
        var tech = await db.Users.FirstOrDefaultAsync(u => u.UserId == vm.TechnicianId && u.Role == Roles.Technician && u.Status == "Active");
        if (tech == null) { Error("Choose an active technician."); return RedirectToAction(nameof(Details), new { id = vm.Id }); }

        bool reassign = r.Status is ServiceRequestStatus.Confirmed or ServiceRequestStatus.InProgress;
        if (!reassign && !StatusFlow.CanMoveServiceRequest(r.Status, ServiceRequestStatus.Confirmed))
        {
            Error("This request can no longer be confirmed.");
            return RedirectToAction(nameof(Details), new { id = vm.Id });
        }

        r.TechnicianId = tech.UserId;
        if (!reassign) r.Status = ServiceRequestStatus.Confirmed;
        if (!string.IsNullOrWhiteSpace(vm.Remarks)) r.Remarks = vm.Remarks.Trim().Length > 300 ? vm.Remarks.Trim()[..300] : vm.Remarks.Trim();
        await db.SaveChangesAsync();

        if (!reassign && r.Service.Fee > 0 && r.Resident.UnitId is int unitId)
            await invoices.CreateAsync("Service", unitId, r.ResidentId, r.Service.Fee, DateOnly.FromDateTime(DateTime.Now.AddDays(7)), serviceRequestId: r.ServiceRequestId);

        await notify.ToUserAsync(tech.UserId, "New job assigned", $"{r.Service.Name} on {r.PreferredDate:dd MMM} {r.PreferredTime:h:mm tt}", "/Work/Service/" + r.ServiceRequestId);
        await notify.ToUserAsync(r.ResidentId, "Service request confirmed", $"{r.Service.Name}: {tech.Name} will attend.", "/Service/Details/" + r.ServiceRequestId);
        Success(reassign ? $"Technician changed to {tech.Name}." : $"Request confirmed and assigned to {tech.Name}.");
        return RedirectToAction(nameof(Details), new { id = vm.Id });
    }
}

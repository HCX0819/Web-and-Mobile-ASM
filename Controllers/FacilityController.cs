using CondoCare.Models;
using CondoCare.Services;
using CondoCare.ViewModels.Facility;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Controllers;

// Module 4: Facility maintenance (PIC: Heng).
public class FacilityController(CondoCareContext db, UploadService uploads) : BaseController
{
    private const string PhotoFolder = "facilities";

    // FR-4.4: residents browse the catalog by category.
    [Authorize(Roles = Roles.Resident + "," + Roles.Admin)]
    public async Task<IActionResult> Index(string? category)
    {
        var query = db.Facilities.Where(f => f.IsActive);
        if (!string.IsNullOrEmpty(category)) query = query.Where(f => f.Category == category);
        ViewBag.Category = category;
        ViewBag.Categories = await db.Facilities.Where(f => f.IsActive).Select(f => f.Category).Distinct().OrderBy(c => c).ToListAsync();
        return View(await query.OrderBy(f => f.Category).ThenBy(f => f.Name).ToListAsync());
    }

    [Authorize(Roles = Roles.Resident + "," + Roles.Admin)]
    public async Task<IActionResult> Details(int id)
    {
        var f = await db.Facilities.FindAsync(id);
        if (f == null || (!f.IsActive && !User.IsInRole(Roles.Admin))) return NotFound();
        var today = DateOnly.FromDateTime(DateTime.Now);
        ViewBag.Blocked = await db.BlockedSlots.Where(s => s.FacilityId == id && s.Date >= today).OrderBy(s => s.Date).ThenBy(s => s.StartTime).Take(5).ToListAsync();
        return View(f);
    }

    // ---------- Admin CRUD (FR-4.1, FR-4.2) ----------

    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Manage(string? search, string? category)
    {
        var query = db.Facilities.AsQueryable();
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(f => f.Name.Contains(search));
        if (!string.IsNullOrEmpty(category)) query = query.Where(f => f.Category == category);
        ViewBag.Search = search; ViewBag.Category = category;
        return View(await query.OrderBy(f => f.Name).ToListAsync());
    }

    private async Task ValidateFacilityAsync(FacilityVM vm)
    {
        if (!Lists.FacilityCategories.Contains(vm.Category))
            ModelState.AddModelError(nameof(vm.Category), "Choose a category from the list.");
        if (await db.Facilities.AnyAsync(f => f.Name == vm.Name.Trim() && f.FacilityId != vm.FacilityId))
            ModelState.AddModelError(nameof(vm.Name), "Another facility already has this name.");
    }

    private static void Apply(Models.Facility f, FacilityVM vm)
    {
        f.Name = vm.Name.Trim(); f.Category = vm.Category; f.Description = vm.Description.Trim();
        f.OpenTime = vm.OpenTime!.Value; f.CloseTime = vm.CloseTime!.Value; f.Fee = vm.Fee!.Value;
        f.RequiresApproval = vm.RequiresApproval; f.MaxBookingsPerDay = vm.MaxBookingsPerDay!.Value; f.IsActive = vm.IsActive;
    }

    [Authorize(Roles = Roles.Admin)]
    public IActionResult Create() => View("Edit", new FacilityVM { OpenTime = new TimeOnly(8, 0), CloseTime = new TimeOnly(22, 0), Fee = 0 });

    [Authorize(Roles = Roles.Admin), HttpPost]
    public async Task<IActionResult> Create(FacilityVM vm)
    {
        if (ModelState.IsValid) await ValidateFacilityAsync(vm);
        if (!ModelState.IsValid) return View("Edit", vm);

        var f = new Models.Facility();
        Apply(f, vm);
        if (vm.Photo != null) f.PhotoFileName = await uploads.SaveAsync(vm.Photo, PhotoFolder);
        db.Facilities.Add(f);
        await db.SaveChangesAsync();
        Success($"Facility {f.Name} created.");
        return RedirectToAction(nameof(Manage));
    }

    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Edit(int id)
    {
        var f = await db.Facilities.FindAsync(id);
        if (f == null) return NotFound();
        return View(new FacilityVM
        {
            FacilityId = f.FacilityId, Name = f.Name, Category = f.Category, Description = f.Description,
            OpenTime = f.OpenTime, CloseTime = f.CloseTime, Fee = f.Fee, RequiresApproval = f.RequiresApproval,
            MaxBookingsPerDay = f.MaxBookingsPerDay, IsActive = f.IsActive, PhotoFileName = f.PhotoFileName
        });
    }

    [Authorize(Roles = Roles.Admin), HttpPost]
    public async Task<IActionResult> Edit(int id, FacilityVM vm)
    {
        var f = await db.Facilities.FindAsync(id);
        if (f == null) return NotFound();
        vm.FacilityId = id;
        vm.PhotoFileName = f.PhotoFileName;
        if (ModelState.IsValid) await ValidateFacilityAsync(vm);
        if (!ModelState.IsValid) return View(vm);

        Apply(f, vm);
        if (vm.Photo != null || vm.RemovePhoto)
        {
            uploads.Delete(f.PhotoFileName, PhotoFolder);
            f.PhotoFileName = vm.Photo != null ? await uploads.SaveAsync(vm.Photo, PhotoFolder) : null;
        }
        await db.SaveChangesAsync();
        Success($"Facility {f.Name} updated.");
        return RedirectToAction(nameof(Manage));
    }

    [Authorize(Roles = Roles.Admin), HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var f = await db.Facilities.FindAsync(id);
        if (f == null) return NotFound();
        if (await db.Bookings.AnyAsync(b => b.FacilityId == id))
        {
            Error($"{f.Name} has booking history, so it cannot be deleted. Set it to inactive instead.");
            return RedirectToAction(nameof(Manage));
        }
        db.BlockedSlots.RemoveRange(db.BlockedSlots.Where(s => s.FacilityId == id));
        db.Facilities.Remove(f);
        await db.SaveChangesAsync();
        uploads.Delete(f.PhotoFileName, PhotoFolder);
        Success($"Facility {f.Name} deleted.");
        return RedirectToAction(nameof(Manage));
    }

    // ---------- Blocked slots for maintenance (FR-4.3) ----------

    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Blocked(int id)
    {
        var f = await db.Facilities.FindAsync(id);
        if (f == null) return NotFound();
        ViewBag.Facility = f;
        var today = DateOnly.FromDateTime(DateTime.Now);
        ViewBag.Slots = await db.BlockedSlots.Where(s => s.FacilityId == id && s.Date >= today.AddDays(-30))
            .OrderByDescending(s => s.Date).ThenBy(s => s.StartTime).ToListAsync();
        return View(new BlockedSlotVM { FacilityId = id, Date = today.AddDays(1), StartTime = f.OpenTime, EndTime = f.CloseTime });
    }

    [Authorize(Roles = Roles.Admin), HttpPost]
    public async Task<IActionResult> Blocked(BlockedSlotVM vm)
    {
        var f = await db.Facilities.FindAsync(vm.FacilityId);
        if (f == null) return NotFound();
        if (ModelState.IsValid && (vm.StartTime < f.OpenTime || vm.EndTime > f.CloseTime))
            ModelState.AddModelError(nameof(vm.EndTime), $"The block must be within operating hours ({f.OpenTime:h:mm tt} - {f.CloseTime:h:mm tt}).");
        if (!ModelState.IsValid)
        {
            ViewBag.Facility = f;
            ViewBag.Slots = await db.BlockedSlots.Where(s => s.FacilityId == f.FacilityId).OrderByDescending(s => s.Date).ToListAsync();
            return View(vm);
        }

        db.BlockedSlots.Add(new BlockedSlot { FacilityId = f.FacilityId, Date = vm.Date!.Value, StartTime = vm.StartTime!.Value, EndTime = vm.EndTime!.Value, Reason = vm.Reason.Trim() });
        await db.SaveChangesAsync();

        int affected = await db.Bookings.CountAsync(b => b.FacilityId == f.FacilityId && b.Date == vm.Date
            && BookingStatus.Active.Contains(b.Status) && b.StartTime < vm.EndTime && vm.StartTime < b.EndTime);
        if (affected > 0) Error($"Slot blocked. Note: {affected} existing booking(s) overlap this time. Please contact the residents or cancel them from the Bookings page.");
        else Success("Time slot blocked for maintenance.");
        return RedirectToAction(nameof(Blocked), new { id = f.FacilityId });
    }

    [Authorize(Roles = Roles.Admin), HttpPost]
    public async Task<IActionResult> DeleteBlocked(int id)
    {
        var slot = await db.BlockedSlots.FindAsync(id);
        if (slot == null) return NotFound();
        db.BlockedSlots.Remove(slot);
        await db.SaveChangesAsync();
        Success("Blocked slot removed.");
        return RedirectToAction(nameof(Blocked), new { id = slot.FacilityId });
    }
}

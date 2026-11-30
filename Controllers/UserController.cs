using CondoCare.Models;
using CondoCare.Services;
using CondoCare.ViewModels.Admin;
using CondoCare.ViewModels.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace CondoCare.Controllers;

// Module 2: User and resident maintenance (PIC: Gan). The admin acts as the property manager.
[Authorize(Roles = Roles.Admin)]
public class UserController(CondoCareContext db, ImportService importer, EmailService email, IMemoryCache cache) : BaseController
{
    // FR-2.2, FR-2.5: list with search, filters and paging.
    public async Task<IActionResult> Index(string? search, string? role, string? status, int? unitId, int page = 1)
    {
        var query = db.Users.Include(u => u.Unit).AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(u => u.Name.Contains(search) || u.Email.Contains(search) || (u.Phone != null && u.Phone.Contains(search)));
        if (!string.IsNullOrEmpty(role)) query = query.Where(u => u.Role == role);
        if (!string.IsNullOrEmpty(status)) query = query.Where(u => u.Status == status);
        if (unitId != null) query = query.Where(u => u.UnitId == unitId);

        ViewBag.Search = search; ViewBag.Role = role; ViewBag.Status = status; ViewBag.UnitId = unitId;
        await LoadUnitsAsync();
        return View(await PagedList<User>.CreateAsync(query.OrderBy(u => u.Role).ThenBy(u => u.Name), page));
    }

    private async Task LoadUnitsAsync() =>
        ViewBag.Units = new SelectList(await db.Units.OrderBy(u => u.Block).ThenBy(u => u.UnitNo).ToListAsync(), "UnitId", "UnitNo");

    [AcceptVerbs("GET", "POST")]
    public async Task<IActionResult> CheckEmail(string email, int userId) =>
        Json(!await db.Users.AnyAsync(u => u.Email == email.Trim() && u.UserId != userId));

    // Server-side checks that need the database: unique email and one owner per unit (BR-15).
    private async Task ValidateUserAsync(UserVM vm)
    {
        if (await db.Users.AnyAsync(u => u.Email == vm.Email.Trim() && u.UserId != vm.UserId))
            ModelState.AddModelError(nameof(vm.Email), "This email is already in use.");

        if (vm.Role == Roles.Resident)
        {
            if (vm.UnitId == null || !await db.Units.AnyAsync(u => u.UnitId == vm.UnitId))
                ModelState.AddModelError(nameof(vm.UnitId), "Choose a valid unit.");
            else if (vm.ResidentType == "Owner" && await db.Users.AnyAsync(u => u.UnitId == vm.UnitId && u.ResidentType == "Owner" && u.UserId != vm.UserId))
                ModelState.AddModelError(nameof(vm.ResidentType), "This unit already has an owner. A unit can have only one owner.");
        }
    }

    private static void ApplyRole(User user, UserVM vm)
    {
        user.Name = vm.Name.Trim();
        user.Email = vm.Email.Trim();
        user.Phone = string.IsNullOrWhiteSpace(vm.Phone) ? null : vm.Phone.Trim();
        user.Role = vm.Role;
        user.Status = vm.Status;
        // Staff have no unit (FR-2.3).
        user.UnitId = vm.Role == Roles.Resident ? vm.UnitId : null;
        user.ResidentType = vm.Role == Roles.Resident ? vm.ResidentType : null;
    }

    public async Task<IActionResult> Create()
    {
        await LoadUnitsAsync();
        return View("Edit", new UserVM());
    }

    [HttpPost]
    public async Task<IActionResult> Create(UserVM vm)
    {
        if (string.IsNullOrEmpty(vm.Password)) ModelState.AddModelError(nameof(vm.Password), "An initial password is required.");
        if (ModelState.IsValid) await ValidateUserAsync(vm);
        if (!ModelState.IsValid)
        {
            await LoadUnitsAsync();
            return View("Edit", vm);
        }

        var user = new User { PasswordHash = SecurityHelper.HashPassword(vm.Password!) };
        ApplyRole(user, vm);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        Success($"User {user.Name} has been created.");
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var user = await db.Users.FindAsync(id);
        if (user == null) return NotFound();
        await LoadUnitsAsync();
        return View(new UserVM
        {
            UserId = user.UserId, Name = user.Name, Email = user.Email, Phone = user.Phone, Role = user.Role,
            ResidentType = user.ResidentType, UnitId = user.UnitId, Status = user.Status
        });
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, UserVM vm)
    {
        var user = await db.Users.FindAsync(id);
        if (user == null) return NotFound();
        vm.UserId = id;

        if (id == CurrentUserId && (vm.Role != Roles.Admin || vm.Status != "Active"))
            ModelState.AddModelError(nameof(vm.Status), "You cannot remove your own admin access or deactivate yourself.");
        if (ModelState.IsValid) await ValidateUserAsync(vm);
        if (!ModelState.IsValid)
        {
            await LoadUnitsAsync();
            return View(vm);
        }

        ApplyRole(user, vm);
        if (!string.IsNullOrEmpty(vm.Password)) user.PasswordHash = SecurityHelper.HashPassword(vm.Password);
        await db.SaveChangesAsync();
        Success($"User {user.Name} has been updated.");
        return RedirectToAction(nameof(Index));
    }

    // Activate or deactivate (FR-2.2).
    [HttpPost]
    public async Task<IActionResult> ToggleStatus(int id)
    {
        var user = await db.Users.FindAsync(id);
        if (user == null) return NotFound();
        if (id == CurrentUserId) { Error("You cannot deactivate yourself."); return RedirectToAction(nameof(Index)); }
        if (user.Status == "Pending") { Error("Approve or reject pending registrations from the Pending Approvals page."); return RedirectToAction(nameof(Index)); }

        user.Status = user.Status == "Active" ? "Inactive" : "Active";
        await db.SaveChangesAsync();
        Success($"{user.Name} is now {user.Status}.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var user = await db.Users.FindAsync(id);
        if (user == null) return NotFound();
        if (id == CurrentUserId) { Error("You cannot delete your own account."); return RedirectToAction(nameof(Index)); }

        try
        {
            db.TokenRecords.RemoveRange(db.TokenRecords.Where(t => t.UserId == id));
            db.Users.Remove(user);
            await db.SaveChangesAsync();
            Success($"User {user.Name} has been deleted.");
        }
        catch (DbUpdateException)
        {
            Error($"{user.Name} has bookings, invoices or other records, so the account cannot be deleted. Deactivate it instead.");
        }
        return RedirectToAction(nameof(Index));
    }

    // ---------- Pending registrations (FR-2.4) ----------

    public async Task<IActionResult> Pending()
    {
        var pending = await db.Users.Include(u => u.Unit).Where(u => u.Status == "Pending" && u.Role == Roles.Resident)
            .OrderBy(u => u.UserId).ToListAsync();
        var ids = pending.Select(p => p.UserId).ToList();
        ViewBag.Verified = (await db.TokenRecords.Where(t => ids.Contains(t.UserId) && t.Purpose == "Activation" && t.IsUsed)
            .Select(t => t.UserId).ToListAsync()).ToHashSet();
        ViewBag.UnitsWithOwner = (await db.Users.Where(u => u.ResidentType == "Owner" && u.UnitId != null && u.Status != "Pending")
            .Select(u => u.UnitId!.Value).ToListAsync()).ToHashSet();
        return View(pending);
    }

    [HttpPost]
    public async Task<IActionResult> Approve(ApproveVM vm)
    {
        var user = await db.Users.Include(u => u.Unit).FirstOrDefaultAsync(u => u.UserId == vm.UserId && u.Status == "Pending");
        if (user == null) return NotFound();
        if (!ModelState.IsValid) { Error("Choose Owner or Tenant."); return RedirectToAction(nameof(Pending)); }

        bool verified = await db.TokenRecords.AnyAsync(t => t.UserId == user.UserId && t.Purpose == "Activation" && t.IsUsed);
        if (!verified) { Error($"{user.Name} has not verified their email yet."); return RedirectToAction(nameof(Pending)); }
        if (vm.ResidentType == "Owner" && await db.Users.AnyAsync(u => u.UnitId == user.UnitId && u.ResidentType == "Owner" && u.UserId != user.UserId))
        {
            Error($"Unit {user.Unit?.UnitNo} already has an owner. Approve {user.Name} as a tenant instead.");
            return RedirectToAction(nameof(Pending));
        }

        user.Status = "Active";
        user.ResidentType = vm.ResidentType;
        await db.SaveChangesAsync();
        await email.SendAsync(user.Email, user.Name, "Your CondoCare account is approved",
            $"<p>Dear {System.Net.WebUtility.HtmlEncode(user.Name)},</p><p>Your registration for unit {user.Unit?.UnitNo} has been approved. You can now log in.</p>" +
            EmailService.Button(BaseUrl + Url.Action("Login", "Account"), "Log in"));
        Success($"{user.Name} has been approved as {vm.ResidentType.ToLower()} of {user.Unit?.UnitNo}.");
        return RedirectToAction(nameof(Pending));
    }

    [HttpPost]
    public async Task<IActionResult> Reject(int id)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.UserId == id && u.Status == "Pending");
        if (user == null) return NotFound();

        // A rejected registration is removed, so no unneeded data is kept (AR-11).
        db.TokenRecords.RemoveRange(db.TokenRecords.Where(t => t.UserId == id));
        db.Users.Remove(user);
        await db.SaveChangesAsync();
        await email.SendAsync(user.Email, user.Name, "Your CondoCare registration",
            $"<p>Dear {System.Net.WebUtility.HtmlEncode(user.Name)},</p><p>We could not approve your registration. Please contact the management office for help.</p>");
        Success($"The registration of {user.Name} has been rejected.");
        return RedirectToAction(nameof(Pending));
    }

    // ---------- Batch import (AF-3) ----------

    public IActionResult Import() => View(new ImportResultVM());

    public IActionResult ImportTemplate() =>
        File(System.Text.Encoding.UTF8.GetBytes(ImportService.Template()), "text/csv", "condocare-import-template.csv");

    [HttpPost, RequestSizeLimit(1_048_576)]
    public async Task<IActionResult> Import(IFormFile? file)
    {
        string ext = Path.GetExtension(file?.FileName ?? "").ToLowerInvariant();
        if (file == null || file.Length == 0 || (ext != ".csv" && ext != ".txt"))
        {
            ModelState.AddModelError("", "Choose a CSV or text file to import.");
            return View(new ImportResultVM());
        }

        using var stream = file.OpenReadStream();
        var result = await importer.ImportAsync(stream, Path.GetFileName(file.FileName),
            token => BaseUrl + Url.Action("ResetPassword", "Account", new { token }));

        if (result.Rows.Any(r => !r.Ok))
        {
            result.ErrorReportKey = Guid.NewGuid().ToString("N");
            cache.Set("import:" + result.ErrorReportKey, ImportService.ErrorReport(result), TimeSpan.FromMinutes(30));
        }
        return View(result);
    }

    public IActionResult ImportErrors(string key) =>
        cache.TryGetValue("import:" + key, out string? report) && report != null
            ? File(System.Text.Encoding.UTF8.GetBytes(report), "text/csv", "import-errors.csv")
            : NotFound();
}

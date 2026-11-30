using CondoCare.Models;
using CondoCare.Services;
using CondoCare.ViewModels.Admin;
using CondoCare.ViewModels.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Controllers;

// Module 2: Blocks and units (PIC: Gan). Each unit has a registration code for resident sign-up (FR-2.1).
[Authorize(Roles = Roles.Admin)]
public class UnitController(CondoCareContext db) : BaseController
{
    public async Task<IActionResult> Index(string? search, string? block, int page = 1)
    {
        var query = db.Units.Include(u => u.Users).Include(u => u.ParkingLots).AsQueryable();
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(u => u.UnitNo.Contains(search) || u.RegistrationCode.Contains(search));
        if (!string.IsNullOrEmpty(block)) query = query.Where(u => u.Block == block);

        ViewBag.Search = search; ViewBag.Block = block;
        ViewBag.Blocks = await db.Units.Select(u => u.Block).Distinct().OrderBy(b => b).ToListAsync();
        return View(await PagedList<Unit>.CreateAsync(query.OrderBy(u => u.Block).ThenBy(u => u.Floor).ThenBy(u => u.UnitNo), page));
    }

    private async Task<string> NewCodeAsync(UnitVM vm)
    {
        string code;
        do code = SecurityHelper.NewRegistrationCode(vm.Block, vm.Floor ?? 0, vm.UnitNo);
        while (await db.Units.AnyAsync(u => u.RegistrationCode == code));
        return code;
    }

    // Unit number must be unique within a block.
    private async Task ValidateUnitAsync(UnitVM vm)
    {
        if (await db.Units.AnyAsync(u => u.Block == vm.Block && u.UnitNo == vm.UnitNo && u.UnitId != vm.UnitId))
            ModelState.AddModelError(nameof(vm.UnitNo), $"Unit {vm.UnitNo} already exists in block {vm.Block}.");
    }

    public IActionResult Create() => View("Edit", new UnitVM());

    [HttpPost]
    public async Task<IActionResult> Create(UnitVM vm)
    {
        vm.Block = vm.Block?.Trim().ToUpperInvariant() ?? "";
        vm.UnitNo = vm.UnitNo?.Trim().ToUpperInvariant() ?? "";
        if (ModelState.IsValid) await ValidateUnitAsync(vm);
        if (!ModelState.IsValid) return View("Edit", vm);

        var unit = new Unit { Block = vm.Block, Floor = vm.Floor!.Value, UnitNo = vm.UnitNo, RegistrationCode = await NewCodeAsync(vm) };
        db.Units.Add(unit);
        await db.SaveChangesAsync();
        Success($"Unit {unit.UnitNo} created. Registration code: {unit.RegistrationCode}");
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var unit = await db.Units.FindAsync(id);
        if (unit == null) return NotFound();
        return View(new UnitVM { UnitId = unit.UnitId, Block = unit.Block, Floor = unit.Floor, UnitNo = unit.UnitNo, RegistrationCode = unit.RegistrationCode });
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, UnitVM vm)
    {
        var unit = await db.Units.FindAsync(id);
        if (unit == null) return NotFound();
        vm.UnitId = id;
        vm.Block = vm.Block?.Trim().ToUpperInvariant() ?? "";
        vm.UnitNo = vm.UnitNo?.Trim().ToUpperInvariant() ?? "";
        if (ModelState.IsValid) await ValidateUnitAsync(vm);
        if (!ModelState.IsValid) { vm.RegistrationCode = unit.RegistrationCode; return View(vm); }

        unit.Block = vm.Block; unit.Floor = vm.Floor!.Value; unit.UnitNo = vm.UnitNo;
        await db.SaveChangesAsync();
        Success($"Unit {unit.UnitNo} updated.");
        return RedirectToAction(nameof(Index));
    }

    // Issues a new code, for example when the old one was shared with the wrong person.
    [HttpPost]
    public async Task<IActionResult> RegenerateCode(int id)
    {
        var unit = await db.Units.FindAsync(id);
        if (unit == null) return NotFound();
        unit.RegistrationCode = await NewCodeAsync(new UnitVM { Block = unit.Block, Floor = unit.Floor, UnitNo = unit.UnitNo });
        await db.SaveChangesAsync();
        Success($"New registration code for {unit.UnitNo}: {unit.RegistrationCode}");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var unit = await db.Units.Include(u => u.Users).FirstOrDefaultAsync(u => u.UnitId == id);
        if (unit == null) return NotFound();
        if (unit.Users.Count > 0) { Error($"Unit {unit.UnitNo} still has residents. Move or remove them first."); return RedirectToAction(nameof(Index)); }

        try
        {
            db.Units.Remove(unit);
            await db.SaveChangesAsync();
            Success($"Unit {unit.UnitNo} deleted.");
        }
        catch (DbUpdateException)
        {
            Error($"Unit {unit.UnitNo} has invoices or parking lots, so it cannot be deleted.");
        }
        return RedirectToAction(nameof(Index));
    }
}

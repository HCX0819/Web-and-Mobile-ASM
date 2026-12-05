using CondoCare.Models;
using CondoCare.ViewModels.Visitor;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Controllers;

// Module 10: Guard gate (PIC: Chan). Check visitors in and out by QR pass (FR-10.3, FR-10.4, AF-13).
// Guards see only visitor passes (BR-13).
[Authorize(Roles = Roles.Guard)]
public class GateController(CondoCareContext db) : BaseController
{
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    public IActionResult Index() => View();

    private IQueryable<VisitorPass> Passes() => db.VisitorPasses.Include(v => v.User).ThenInclude(u => u.Unit);

    // A pass is valid only on its visit date, can be checked in once,
    // and can be checked out only after check-in (BR-09).
    private static PassCheckResult Check(VisitorPass? v)
    {
        if (v == null) return new PassCheckResult { Message = "Pass not found. The QR code is not a CondoCare visitor pass." };

        var result = new PassCheckResult
        {
            Found = true, VisitorPassId = v.VisitorPassId, VisitorName = v.VisitorName, VisitorPhone = v.VisitorPhone, VehiclePlate = v.VehiclePlate,
            VisitDate = v.VisitDate.ToString("ddd, dd MMM yyyy"), Host = v.User.Name, Unit = v.User.Unit?.UnitNo,
            Status = v.Status, CheckInTime = v.CheckInTime?.ToString("h:mm tt")
        };
        switch (v.Status)
        {
            case VisitorStatus.Registered when v.VisitDate == Today:
                result.CanCheckIn = true; result.Message = "Valid pass. The visitor may enter."; break;
            case VisitorStatus.Registered when v.VisitDate > Today:
                result.Message = $"Not valid yet. This pass is for {v.VisitDate:dd MMM yyyy}."; break;
            case VisitorStatus.Registered:
            case VisitorStatus.Expired:
                result.Message = "Expired. The visit date has passed."; break;
            case VisitorStatus.CheckedIn:
                result.CanCheckOut = true; result.Message = $"Already inside since {v.CheckInTime:h:mm tt}. Check the visitor out when they leave."; break;
            case VisitorStatus.CheckedOut:
                result.Message = $"Already used. The visitor left at {v.CheckOutTime:h:mm tt}."; break;
            case VisitorStatus.Cancelled:
                result.Message = "Cancelled by the resident. Do not allow entry."; break;
        }
        return result;
    }

    // AJAX lookup by the scanned QR code.
    public async Task<IActionResult> Lookup(string code) =>
        Json(Check(await Passes().FirstOrDefaultAsync(v => v.QrCode == (code ?? "").Trim())));

    [HttpPost]
    public async Task<IActionResult> CheckIn(int id)
    {
        var v = await Passes().FirstOrDefaultAsync(x => x.VisitorPassId == id);
        var check = Check(v);
        if (!check.CanCheckIn) return Json(new { ok = false, message = check.Message });

        v!.Status = VisitorStatus.CheckedIn;
        v.CheckInTime = DateTime.Now;
        await db.SaveChangesAsync();
        return Json(new { ok = true, message = $"{v.VisitorName} checked in at {v.CheckInTime:h:mm tt}." });
    }

    [HttpPost]
    public async Task<IActionResult> CheckOut(int id)
    {
        var v = await Passes().FirstOrDefaultAsync(x => x.VisitorPassId == id);
        var check = Check(v);
        if (!check.CanCheckOut)
            return Json(new { ok = false, message = v?.Status == VisitorStatus.Registered ? "This visitor has not checked in yet." : check.Message });

        v!.Status = VisitorStatus.CheckedOut;
        v.CheckOutTime = DateTime.Now;
        await db.SaveChangesAsync();
        return Json(new { ok = true, message = $"{v.VisitorName} checked out at {v.CheckOutTime:h:mm tt}." });
    }

    // FR-10.5: today's expected visitors.
    public async Task<IActionResult> Expected(string? search)
    {
        var query = Passes().Where(v => v.VisitDate == Today && v.Status != VisitorStatus.Cancelled);
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(v => v.VisitorName.Contains(search) || v.VisitorPhone.Contains(search) || (v.VehiclePlate != null && v.VehiclePlate.Contains(search)) || (v.User.Unit != null && v.User.Unit.UnitNo.Contains(search)));
        ViewBag.Search = search;
        return View(await query.OrderBy(v => v.Status).ThenBy(v => v.VisitorName).ToListAsync());
    }

    public async Task<IActionResult> Inside() =>
        View(await Passes().Where(v => v.Status == VisitorStatus.CheckedIn).OrderBy(v => v.CheckInTime).ToListAsync());
}

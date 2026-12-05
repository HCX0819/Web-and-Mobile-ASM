using CondoCare.Models;
using CondoCare.Services;
using CondoCare.ViewModels.Shared;
using CondoCare.ViewModels.Visitor;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Controllers;

// Module 10: Visitor management (PIC: Chan). Residents pre-register visitors and get a QR pass.
public class VisitorController(CondoCareContext db, QrService qr, EmailService email) : BaseController
{
    [Authorize(Roles = Roles.Resident)]
    public async Task<IActionResult> Mine(string tab = "upcoming", int page = 1)
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        var query = db.VisitorPasses.Where(v => v.UserId == CurrentUserId);
        query = tab == "history"
            ? query.Where(v => v.VisitDate < today || v.Status == VisitorStatus.CheckedOut || v.Status == VisitorStatus.Cancelled || v.Status == VisitorStatus.Expired).OrderByDescending(v => v.VisitDate)
            : query.Where(v => v.VisitDate >= today && (v.Status == VisitorStatus.Registered || v.Status == VisitorStatus.CheckedIn)).OrderBy(v => v.VisitDate);
        ViewBag.Tab = tab;
        return View(await PagedList<VisitorPass>.CreateAsync(query, page));
    }

    [Authorize(Roles = Roles.Resident)]
    public IActionResult Register() => View(new VisitorPassVM { VisitDate = DateOnly.FromDateTime(DateTime.Now) });

    // FR-10.1, FR-10.2: pre-register a visitor and generate a unique QR pass.
    [Authorize(Roles = Roles.Resident), HttpPost]
    public async Task<IActionResult> Register(VisitorPassVM vm)
    {
        if (!ModelState.IsValid) return View(vm);

        string code;
        do code = SecurityHelper.NewToken();
        while (await db.VisitorPasses.AnyAsync(v => v.QrCode == code));

        var pass = new VisitorPass
        {
            VisitorName = vm.VisitorName.Trim(),
            VisitorPhone = vm.VisitorPhone.Trim(),
            VehiclePlate = string.IsNullOrWhiteSpace(vm.VehiclePlate) ? null : vm.VehiclePlate.Replace(" ", "").ToUpperInvariant(),
            VisitDate = vm.VisitDate!.Value, QrCode = code, Status = VisitorStatus.Registered, UserId = CurrentUserId
        };
        db.VisitorPasses.Add(pass);
        await db.SaveChangesAsync();

        // Send the pass to the resident so it can be forwarded to the visitor.
        var me = await db.Users.Include(u => u.Unit).FirstAsync(u => u.UserId == CurrentUserId);
        await email.SendAsync(me.Email, me.Name, $"Visitor pass for {pass.VisitorName}",
            $"<p>The visitor pass for <b>{System.Net.WebUtility.HtmlEncode(pass.VisitorName)}</b> ({System.Net.WebUtility.HtmlEncode(pass.VisitorPhone)}) on <b>{pass.VisitDate:dddd, dd MMM yyyy}</b> to unit {me.Unit?.UnitNo} is attached.</p><p>Forward the QR code to your visitor and ask them to show it at the guard house.</p>",
            new EmailAttachment($"VisitorPass-{pass.VisitorPassId}.png", qr.GeneratePng(pass.QrCode), "image/png"));

        Success($"Visitor pass created for {pass.VisitorName}.");
        return RedirectToAction(nameof(Pass), new { id = pass.VisitorPassId });
    }

    [Authorize(Roles = Roles.Resident + "," + Roles.Admin)]
    public async Task<IActionResult> Pass(int id)
    {
        var pass = await db.VisitorPasses.Include(v => v.User).ThenInclude(u => u.Unit).FirstOrDefaultAsync(v => v.VisitorPassId == id);
        if (pass == null || (!User.IsInRole(Roles.Admin) && pass.UserId != CurrentUserId)) return NotFound();
        ViewBag.Qr = qr.GenerateDataUri(pass.QrCode);
        return View(pass);
    }

    [Authorize(Roles = Roles.Resident)]
    public async Task<IActionResult> QrImage(int id)
    {
        var pass = await db.VisitorPasses.FirstOrDefaultAsync(v => v.VisitorPassId == id && v.UserId == CurrentUserId);
        if (pass == null) return NotFound();
        return File(qr.GeneratePng(pass.QrCode, 12), "image/png", $"VisitorPass-{pass.VisitorName.Replace(" ", "")}.png");
    }

    // The pass can be cancelled before it is used (FR-10.2).
    [Authorize(Roles = Roles.Resident), HttpPost]
    public async Task<IActionResult> Cancel(int id)
    {
        var pass = await db.VisitorPasses.FirstOrDefaultAsync(v => v.VisitorPassId == id && v.UserId == CurrentUserId);
        if (pass == null) return NotFound();
        if (pass.Status != VisitorStatus.Registered) { Error("Only a pass that has not been used can be cancelled."); return RedirectToAction(nameof(Pass), new { id }); }
        pass.Status = VisitorStatus.Cancelled;
        await db.SaveChangesAsync();
        Success("Visitor pass cancelled.");
        return RedirectToAction(nameof(Mine));
    }

    // FR-10.5: admin visitor log.
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Log(DateOnly? from, DateOnly? to, string? status, string? search, int page = 1)
    {
        var query = db.VisitorPasses.Include(v => v.User).ThenInclude(u => u.Unit).AsQueryable();
        if (from != null) query = query.Where(v => v.VisitDate >= from);
        if (to != null) query = query.Where(v => v.VisitDate <= to);
        if (!string.IsNullOrEmpty(status)) query = query.Where(v => v.Status == status);
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(v => v.VisitorName.Contains(search) || v.VisitorPhone.Contains(search) || (v.VehiclePlate != null && v.VehiclePlate.Contains(search)) || v.User.Name.Contains(search) || (v.User.Unit != null && v.User.Unit.UnitNo.Contains(search)));
        ViewBag.From = from; ViewBag.To = to; ViewBag.Status = status; ViewBag.Search = search;
        return View(await PagedList<VisitorPass>.CreateAsync(query.OrderByDescending(v => v.VisitDate).ThenByDescending(v => v.CheckInTime), page, 15));
    }
}

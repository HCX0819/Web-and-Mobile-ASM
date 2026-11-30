using CondoCare.Models;
using CondoCare.Services;
using CondoCare.ViewModels.Facility;
using CondoCare.ViewModels.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Controllers;

// Module 5: Facility booking (PIC: Heng).
public class BookingController(CondoCareContext db, BookingService bookings, BookingPassService passes, QrService qr) : BaseController
{
    // ---------- Resident ----------

    [Authorize(Roles = Roles.Resident)]
    public async Task<IActionResult> Book(int id, DateOnly? date)
    {
        var f = await db.Facilities.FirstOrDefaultAsync(x => x.FacilityId == id && x.IsActive);
        if (f == null) return NotFound();
        return View(new BookPageVM { Facility = f, Form = new BookingVM { FacilityId = id, Date = date ?? DateOnly.FromDateTime(DateTime.Now) } });
    }

    // AF-5: AJAX availability of one facility on one date.
    [Authorize(Roles = Roles.Resident + "," + Roles.Admin)]
    public async Task<IActionResult> Slots(int id, DateOnly date)
    {
        var f = await db.Facilities.FindAsync(id);
        if (f == null) return NotFound();
        var slots = await bookings.GetScheduleAsync(f, date, CurrentUserId);
        return Json(slots.Select(s => new { start = s.Start.ToString("HH:mm"), end = s.End.ToString("HH:mm"), label = s.Start.ToString("h:mm tt"), endLabel = s.End.ToString("h:mm tt"), state = s.State, note = s.Note }));
    }

    [Authorize(Roles = Roles.Resident), HttpPost]
    public async Task<IActionResult> Book(BookingVM vm)
    {
        var f = await db.Facilities.FirstOrDefaultAsync(x => x.FacilityId == vm.FacilityId);
        if (f == null) return NotFound();
        var user = await db.Users.FirstAsync(u => u.UserId == CurrentUserId);

        // Custom validation against the database (FR-5.2, FR-5.3).
        if (ModelState.IsValid)
            foreach (var error in await bookings.ValidateAsync(f, user.UserId, vm.Date!.Value, vm.StartTime!.Value, vm.EndTime!.Value))
                ModelState.AddModelError("", error);
        if (!ModelState.IsValid) return View(new BookPageVM { Facility = f, Form = vm });

        var booking = await bookings.CreateAsync(f, user, vm.Date!.Value, vm.StartTime!.Value, vm.EndTime!.Value);
        Success(booking.Status switch
        {
            BookingStatus.PendingApproval => "Booking submitted. It is waiting for approval by the management office.",
            BookingStatus.PendingPayment => $"Booking reserved. Please pay RM {f.Fee:N2} to confirm it.",
            _ => "Booking confirmed. Your e-pass has been sent to your email."
        });
        return RedirectToAction(nameof(Details), new { id = booking.BookingId });
    }

    // FR-5.8: upcoming and past bookings.
    [Authorize(Roles = Roles.Resident)]
    public async Task<IActionResult> Mine(string tab = "upcoming", int page = 1)
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        var query = db.Bookings.Include(b => b.Facility).Where(b => b.UserId == CurrentUserId);
        query = tab == "past"
            ? query.Where(b => b.Date < today || !BookingStatus.Active.Contains(b.Status) || b.Status == BookingStatus.Completed).OrderByDescending(b => b.Date).ThenByDescending(b => b.StartTime)
            : query.Where(b => b.Date >= today && BookingStatus.Active.Contains(b.Status) && b.Status != BookingStatus.Completed).OrderBy(b => b.Date).ThenBy(b => b.StartTime);
        ViewBag.Tab = tab;
        return View(await PagedList<Booking>.CreateAsync(query, page));
    }

    // Residents can open only their own bookings (FR-1.7).
    [Authorize(Roles = Roles.Resident + "," + Roles.Admin)]
    public async Task<IActionResult> Details(int id)
    {
        var b = await db.Bookings.Include(x => x.Facility).Include(x => x.User).ThenInclude(u => u.Unit)
            .Include(x => x.Invoices).FirstOrDefaultAsync(x => x.BookingId == id);
        if (b == null || (!User.IsInRole(Roles.Admin) && b.UserId != CurrentUserId)) return NotFound();
        if (b.Status is BookingStatus.Confirmed or BookingStatus.Completed)
            ViewBag.Qr = qr.GenerateDataUri(QrService.BookingPayload(b.BookingId));
        return View(b);
    }

    [Authorize(Roles = Roles.Resident), HttpPost]
    public async Task<IActionResult> Cancel(int id)
    {
        var b = await db.Bookings.FirstOrDefaultAsync(x => x.BookingId == id && x.UserId == CurrentUserId);
        if (b == null) return NotFound();
        string? error = await bookings.CancelAsync(b);
        if (error != null) Error(error); else Success("Booking cancelled. Any payment made will be refunded.");
        return RedirectToAction(nameof(Details), new { id });
    }

    // AF-6: download the e-pass as a PDF.
    [Authorize(Roles = Roles.Resident + "," + Roles.Admin)]
    public async Task<IActionResult> EPass(int id)
    {
        var b = await db.Bookings.FindAsync(id);
        if (b == null || (!User.IsInRole(Roles.Admin) && b.UserId != CurrentUserId)) return NotFound();
        if (b.Status is not (BookingStatus.Confirmed or BookingStatus.Completed)) { Error("The e-pass is available once the booking is confirmed."); return RedirectToAction(nameof(Details), new { id }); }
        var pdf = await passes.GetPdfAsync(id);
        return File(pdf!, "application/pdf", $"EPass-B{id:D5}.pdf");
    }

    // ---------- Admin (FR-5.5, FR-5.8) ----------

    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Admin(int? facilityId, string? status, DateOnly? from, DateOnly? to, string? resident, int page = 1)
    {
        var query = db.Bookings.Include(b => b.Facility).Include(b => b.User).ThenInclude(u => u.Unit).AsQueryable();
        if (facilityId != null) query = query.Where(b => b.FacilityId == facilityId);
        if (!string.IsNullOrEmpty(status)) query = query.Where(b => b.Status == status);
        if (from != null) query = query.Where(b => b.Date >= from);
        if (to != null) query = query.Where(b => b.Date <= to);
        if (!string.IsNullOrWhiteSpace(resident)) query = query.Where(b => b.User.Name.Contains(resident) || (b.User.Unit != null && b.User.Unit.UnitNo.Contains(resident)));

        ViewBag.Facilities = new SelectList(await db.Facilities.OrderBy(f => f.Name).ToListAsync(), "FacilityId", "Name", facilityId);
        ViewBag.Status = status; ViewBag.From = from; ViewBag.To = to; ViewBag.Resident = resident;
        ViewBag.PendingCount = await db.Bookings.CountAsync(b => b.Status == BookingStatus.PendingApproval);
        return View(await PagedList<Booking>.CreateAsync(query.OrderByDescending(b => b.Date).ThenBy(b => b.StartTime), page, 15));
    }

    private Task<Booking?> LoadAsync(int id) =>
        db.Bookings.Include(b => b.Facility).Include(b => b.User).FirstOrDefaultAsync(b => b.BookingId == id);

    [Authorize(Roles = Roles.Admin), HttpPost]
    public async Task<IActionResult> Approve(int id, string? returnUrl)
    {
        var b = await LoadAsync(id);
        if (b == null) return NotFound();
        string? error = await bookings.ApproveAsync(b);
        if (error != null) Error(error); else Success($"Booking of {b.Facility.Name} for {b.User.Name} approved.");
        return RedirectToLocalOr(returnUrl, id);
    }

    [Authorize(Roles = Roles.Admin), HttpPost]
    public async Task<IActionResult> Reject(RejectVM vm, string? returnUrl)
    {
        var b = await LoadAsync(vm.Id);
        if (b == null) return NotFound();
        if (!ModelState.IsValid) { Error("Please give a reason (up to 200 characters) for the rejection."); return RedirectToLocalOr(returnUrl, vm.Id); }
        string? error = await bookings.RejectAsync(b, vm.Reason.Trim());
        if (error != null) Error(error); else Success($"Booking of {b.Facility.Name} for {b.User.Name} rejected.");
        return RedirectToLocalOr(returnUrl, vm.Id);
    }

    [Authorize(Roles = Roles.Admin), HttpPost]
    public async Task<IActionResult> Mark(int id, string status, string? returnUrl)
    {
        var b = await LoadAsync(id);
        if (b == null) return NotFound();
        string? error = await bookings.MarkAsync(b, status);
        if (error != null) Error(error); else Success($"Booking marked as {StatusFlow.Label(status).ToLower()}.");
        return RedirectToLocalOr(returnUrl, id);
    }

    private IActionResult RedirectToLocalOr(string? returnUrl, int id) =>
        !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) ? Redirect(returnUrl) : RedirectToAction(nameof(Details), new { id });
}

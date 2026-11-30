using System.Diagnostics;
using CondoCare.Models;
using CondoCare.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Controllers;

public class HomeController(CondoCareContext db) : BaseController
{
    // Guests see the landing page. Logged-in users go to the home page of their role.
    [AllowAnonymous]
    public async Task<IActionResult> Index()
    {
        if (User.Identity?.IsAuthenticated != true) return View("Landing");
        if (User.IsInRole(Roles.Admin)) return RedirectToAction("Dashboard", "Report");
        if (User.IsInRole(Roles.Technician)) return RedirectToAction("Index", "Work");
        if (User.IsInRole(Roles.Guard)) return RedirectToAction("Index", "Gate");

        var now = DateTime.Now;
        var today = DateOnly.FromDateTime(now);
        int userId = CurrentUserId;
        int? unitId = CurrentUnitId;

        var vm = new ResidentHomeVM
        {
            Announcements = await db.Announcements.Where(a => a.PublishAt <= now)
                .OrderByDescending(a => a.PublishAt).Take(4).ToListAsync(),
            UpcomingBookings = await db.Bookings.Include(b => b.Facility)
                .Where(b => b.UserId == userId && b.Date >= today && BookingStatus.Active.Contains(b.Status) && b.Status != BookingStatus.Completed)
                .OrderBy(b => b.Date).ThenBy(b => b.StartTime).Take(4).ToListAsync(),
            OpenComplaints = await db.Complaints.CountAsync(c => c.ResidentId == userId && ComplaintStatus.Open.Contains(c.Status)),
            OutstandingInvoices = await db.Invoices.CountAsync(i => i.UnitId == unitId && InvoiceStatus.Outstanding.Contains(i.Status)),
            OutstandingAmount = await db.Invoices.Where(i => i.UnitId == unitId && InvoiceStatus.Outstanding.Contains(i.Status)).SumAsync(i => (decimal?)i.Amount) ?? 0,
            VisitorsToday = await db.VisitorPasses.CountAsync(v => v.UserId == userId && v.VisitDate == today && v.Status != VisitorStatus.Cancelled),
        };
        return View(vm);
    }

    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() =>
        View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });

    // Friendly pages for 404 and other status codes.
    [AllowAnonymous]
    public IActionResult Status(int id)
    {
        ViewBag.Code = id;
        return View();
    }
}

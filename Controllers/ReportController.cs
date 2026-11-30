using CondoCare.Models;
using CondoCare.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CondoCare.Controllers;

// Module 12: Reports and dashboard (PIC: Chan). Charts with CSV and PDF export (AF-16).
[Authorize(Roles = Roles.Admin)]
public class ReportController(ReportService reports, InvoiceService invoices, PdfService pdf) : BaseController
{
    public async Task<IActionResult> Dashboard()
    {
        await invoices.FlagOverdueAsync();
        return View(await reports.DashboardAsync());
    }

    // Default range: the current month for activity reports, the last 6 months for payments.
    private static (DateOnly, DateOnly) Range(string key, DateOnly? from, DateOnly? to)
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        var start = from ?? (key == "payments" ? new DateOnly(today.Year, today.Month, 1).AddMonths(-5) : new DateOnly(today.Year, today.Month, 1));
        var end = to ?? (key == "bookings" ? start.AddMonths(1).AddDays(-1) : today);
        if (end < start) (start, end) = (end, start);
        if (end.DayNumber - start.DayNumber > 731) start = end.AddDays(-731);
        return (start, end);
    }

    private async Task<IActionResult> Show(string key, DateOnly? from, DateOnly? to)
    {
        var (start, end) = Range(key, from, to);
        if (key == "payments") await invoices.FlagOverdueAsync();
        return View("Report", await reports.BuildAsync(key, start, end));
    }

    public Task<IActionResult> Bookings(DateOnly? from, DateOnly? to) => Show("bookings", from, to);
    public Task<IActionResult> Complaints(DateOnly? from, DateOnly? to) => Show("complaints", from, to);
    public Task<IActionResult> Parking(DateOnly? from, DateOnly? to) => Show("parking", from, to);
    public Task<IActionResult> Payments(DateOnly? from, DateOnly? to) => Show("payments", from, to);

    public async Task<IActionResult> Export(string key, string format, DateOnly? from, DateOnly? to)
    {
        if (!ReportService.Keys.Contains(key)) return NotFound();
        var (start, end) = Range(key, from, to);
        var vm = await reports.BuildAsync(key, start, end);
        string name = $"{key}-report-{start:yyyyMMdd}-{end:yyyyMMdd}";

        if (format == "pdf")
        {
            var rows = vm.Rows.ToList();
            if (vm.Footer != null) rows.Add(vm.Footer);
            return File(pdf.Report(vm.Title, $"{start:dd MMM yyyy} to {end:dd MMM yyyy}", vm.Headers, rows), "application/pdf", name + ".pdf");
        }
        return File(ReportService.ToCsv(vm), "text/csv", name + ".csv");
    }
}

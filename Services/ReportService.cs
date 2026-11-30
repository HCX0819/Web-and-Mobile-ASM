using System.Globalization;
using System.Text;
using CondoCare.Models;
using CondoCare.ViewModels.Report;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Services;

// Module 12: data queries and aggregation for the dashboard and reports (FR-12.1 to FR-12.5).
// The same ReportVM feeds the page, the chart (AF-16) and the CSV and PDF exports.
public class ReportService(CondoCareContext db)
{
    public static readonly string[] Keys = ["bookings", "complaints", "parking", "payments"];

    private static string Money(decimal v) => v.ToString("N2", CultureInfo.InvariantCulture);

    public async Task<DashboardVM> DashboardAsync()
    {
        var now = DateTime.Now;
        var today = DateOnly.FromDateTime(now);
        var monthStart = new DateTime(now.Year, now.Month, 1);

        var vm = new DashboardVM
        {
            BookingsToday = await db.Bookings.CountAsync(b => b.Date == today && BookingStatus.Active.Contains(b.Status)),
            OpenComplaintsByStatus = await db.Complaints.Where(c => ComplaintStatus.Open.Contains(c.Status))
                .GroupBy(c => c.Status).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count),
            PendingServiceRequests = await db.ServiceRequests.CountAsync(r => r.Status == ServiceRequestStatus.Requested),
            ExpectedVisitorsToday = await db.VisitorPasses.CountAsync(v => v.VisitDate == today && v.Status != VisitorStatus.Cancelled),
            VisitorsInside = await db.VisitorPasses.CountAsync(v => v.Status == VisitorStatus.CheckedIn),
            PendingRegistrations = await db.Users.CountAsync(u => u.Status == "Pending" && u.Role == Roles.Resident),
            PendingBookingApprovals = await db.Bookings.CountAsync(b => b.Status == BookingStatus.PendingApproval),
            OverdueAmount = await db.Invoices.Where(i => i.Status == InvoiceStatus.Overdue).SumAsync(i => (decimal?)i.Amount) ?? 0,
            OverdueCount = await db.Invoices.CountAsync(i => i.Status == InvoiceStatus.Overdue),
            CollectedThisMonth = await db.Payments.Where(p => p.PaidAt >= monthStart).SumAsync(p => (decimal?)p.Amount) ?? 0,
            TodayBookings = await db.Bookings.Include(b => b.Facility).Include(b => b.User).ThenInclude(u => u.Unit)
                .Where(b => b.Date == today && BookingStatus.Active.Contains(b.Status)).OrderBy(b => b.StartTime).Take(8).ToListAsync(),
            LatestComplaints = await db.Complaints.Include(c => c.Resident).ThenInclude(u => u.Unit)
                .Where(c => ComplaintStatus.Open.Contains(c.Status)).OrderByDescending(c => c.CreatedAt).Take(6).ToListAsync(),
        };

        // Collected per month for the last 6 months.
        var sixMonthsAgo = monthStart.AddMonths(-5);
        var payments = await db.Payments.Where(p => p.PaidAt >= sixMonthsAgo).Select(p => new { p.PaidAt, p.Amount }).ToListAsync();
        for (int i = 0; i < 6; i++)
        {
            var m = sixMonthsAgo.AddMonths(i);
            vm.ChartLabels.Add(m.ToString("MMM yyyy"));
            vm.ChartCollected.Add(payments.Where(p => p.PaidAt.Year == m.Year && p.PaidAt.Month == m.Month).Sum(p => p.Amount));
        }
        return vm;
    }

    public Task<ReportVM> BuildAsync(string key, DateOnly from, DateOnly to) => key switch
    {
        "complaints" => ComplaintsAsync(from, to),
        "parking" => ParkingAsync(from, to),
        "payments" => PaymentsAsync(from, to),
        _ => BookingsAsync(from, to)
    };

    // FR-12.2: bookings by facility and date range.
    private async Task<ReportVM> BookingsAsync(DateOnly from, DateOnly to)
    {
        var bookings = await db.Bookings.Include(b => b.Facility).Where(b => b.Date >= from && b.Date <= to).ToListAsync();
        var paid = await db.Invoices.Where(i => i.BookingId != null && i.Status == InvoiceStatus.Paid && i.Booking!.Date >= from && i.Booking.Date <= to)
            .Select(i => new { i.Booking!.FacilityId, i.Amount }).ToListAsync();
        var facilities = await db.Facilities.OrderBy(f => f.Name).ToListAsync();

        string[] used = [BookingStatus.Confirmed, BookingStatus.Completed];
        string[] pending = [BookingStatus.PendingApproval, BookingStatus.PendingPayment];
        string[] lost = [BookingStatus.Cancelled, BookingStatus.Rejected, BookingStatus.NoShow];

        var vm = new ReportVM
        {
            Key = "bookings", Title = "Booking summary", From = from, To = to, Stacked = true,
            Headers = ["Facility", "Total", "Confirmed / completed", "Pending", "Cancelled / rejected / no-show", "Hours used", "Fees collected (RM)"]
        };
        var sUsed = new List<decimal>(); var sPending = new List<decimal>(); var sLost = new List<decimal>();
        foreach (var f in facilities)
        {
            var fb = bookings.Where(b => b.FacilityId == f.FacilityId).ToList();
            int u = fb.Count(b => used.Contains(b.Status)), p = fb.Count(b => pending.Contains(b.Status)), l = fb.Count(b => lost.Contains(b.Status));
            double hours = fb.Where(b => used.Contains(b.Status)).Sum(b => (b.EndTime - b.StartTime).TotalHours);
            decimal fees = paid.Where(x => x.FacilityId == f.FacilityId).Sum(x => x.Amount);
            vm.Rows.Add([f.Name, fb.Count.ToString(), u.ToString(), p.ToString(), l.ToString(), hours.ToString("0.#"), Money(fees)]);
            vm.ChartLabels.Add(f.Name); sUsed.Add(u); sPending.Add(p); sLost.Add(l);
        }
        vm.Series = [new("Confirmed / completed", sUsed), new("Pending", sPending), new("Cancelled / rejected / no-show", sLost)];
        vm.Footer = ["Total", bookings.Count.ToString(), sUsed.Sum().ToString("0"), sPending.Sum().ToString("0"), sLost.Sum().ToString("0"),
            bookings.Where(b => used.Contains(b.Status)).Sum(b => (b.EndTime - b.StartTime).TotalHours).ToString("0.#"), Money(paid.Sum(x => x.Amount))];

        var busiest = facilities.Zip(sUsed).OrderByDescending(x => x.Second).FirstOrDefault();
        vm.Highlights["Bookings"] = bookings.Count.ToString();
        vm.Highlights["Busiest facility"] = busiest.Second > 0 ? busiest.First.Name : "-";
        vm.Highlights["Fees collected"] = "RM " + Money(paid.Sum(x => x.Amount));
        vm.Highlights["Cancellation rate"] = bookings.Count == 0 ? "-" : (sLost.Sum() * 100m / bookings.Count).ToString("0") + "%";
        return vm;
    }

    // FR-12.3: complaints by category and status, with average rating.
    private async Task<ReportVM> ComplaintsAsync(DateOnly from, DateOnly to)
    {
        var start = from.ToDateTime(TimeOnly.MinValue); var end = to.ToDateTime(TimeOnly.MaxValue);
        var complaints = await db.Complaints.Where(c => c.CreatedAt >= start && c.CreatedAt <= end).ToListAsync();

        var vm = new ReportVM
        {
            Key = "complaints", Title = "Complaint summary", From = from, To = to, Stacked = true,
            Headers = ["Category", "Total", .. ComplaintStatus.All.Select(StatusFlow.Label), "Average rating"]
        };
        var series = ComplaintStatus.All.ToDictionary(s => s, _ => new List<decimal>());
        foreach (var cat in Lists.ComplaintCategories)
        {
            var cc = complaints.Where(c => c.Category == cat).ToList();
            if (cc.Count == 0) continue;
            var rated = cc.Where(c => c.Rating != null).ToList();
            vm.Rows.Add([cat, cc.Count.ToString(), .. ComplaintStatus.All.Select(s => cc.Count(c => c.Status == s).ToString()),
                rated.Count == 0 ? "-" : rated.Average(c => c.Rating!.Value).ToString("0.0") + " / 5"]);
            vm.ChartLabels.Add(cat);
            foreach (var s in ComplaintStatus.All) series[s].Add(cc.Count(c => c.Status == s));
        }
        vm.Series = [.. ComplaintStatus.All.Select(s => new ChartSeries(StatusFlow.Label(s), series[s]))];
        var allRated = complaints.Where(c => c.Rating != null).ToList();
        vm.Footer = ["Total", complaints.Count.ToString(), .. ComplaintStatus.All.Select(s => complaints.Count(c => c.Status == s).ToString()),
            allRated.Count == 0 ? "-" : allRated.Average(c => c.Rating!.Value).ToString("0.0") + " / 5"];

        vm.Highlights["Complaints"] = complaints.Count.ToString();
        vm.Highlights["Still open"] = complaints.Count(c => ComplaintStatus.Open.Contains(c.Status)).ToString();
        vm.Highlights["Average rating"] = allRated.Count == 0 ? "-" : allRated.Average(c => c.Rating!.Value).ToString("0.0") + " / 5";
        vm.Highlights["Top category"] = complaints.GroupBy(c => c.Category).OrderByDescending(g => g.Count()).FirstOrDefault()?.Key ?? "-";
        return vm;
    }

    // FR-12.4: lot occupancy by zone and rental income in the date range.
    private async Task<ReportVM> ParkingAsync(DateOnly from, DateOnly to)
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        var lots = await db.ParkingLots.Include(p => p.Rentals).ToListAsync();
        var start = from.ToDateTime(TimeOnly.MinValue); var end = to.ToDateTime(TimeOnly.MaxValue);
        var income = await db.Payments.Where(p => p.Invoice.Type == "Parking" && p.PaidAt >= start && p.PaidAt <= end && p.Invoice.Status == InvoiceStatus.Paid)
            .Select(p => new { p.Amount, p.Invoice.ParkingRental!.ParkingLot.Zone }).ToListAsync();

        var vm = new ReportVM
        {
            Key = "parking", Title = "Parking summary", From = from, To = to, Stacked = true,
            Headers = ["Zone", "Lots", "Available", "Assigned", "Rented out", "Under maintenance", "Occupancy", "Rental income (RM)"]
        };
        var sA = new List<decimal>(); var sAs = new List<decimal>(); var sR = new List<decimal>(); var sM = new List<decimal>();
        foreach (var zone in lots.Select(l => l.Zone).Distinct().OrderBy(z => z))
        {
            var zl = lots.Where(l => l.Zone == zone).ToList();
            int rented = zl.Count(l => l.Rentals.Any(r => r.Status == RentalStatus.Active));
            int available = zl.Count(l => l.Status == "Available"), maint = zl.Count(l => l.Status == "UnderMaintenance");
            int assigned = zl.Count(l => l.Status == "Assigned") - rented;
            decimal occ = zl.Count == 0 ? 0 : (assigned + rented) * 100m / zl.Count;
            vm.Rows.Add([zone, zl.Count.ToString(), available.ToString(), assigned.ToString(), rented.ToString(), maint.ToString(), occ.ToString("0") + "%",
                Money(income.Where(i => i.Zone == zone).Sum(i => i.Amount))]);
            vm.ChartLabels.Add("Zone " + zone); sA.Add(available); sAs.Add(assigned); sR.Add(rented); sM.Add(maint);
        }
        vm.Series = [new("Available", sA), new("Assigned", sAs), new("Rented out", sR), new("Under maintenance", sM)];
        int total = lots.Count, used = (int)(sAs.Sum() + sR.Sum());
        vm.Footer = ["Total", total.ToString(), sA.Sum().ToString("0"), sAs.Sum().ToString("0"), sR.Sum().ToString("0"), sM.Sum().ToString("0"),
            total == 0 ? "-" : (used * 100m / total).ToString("0") + "%", Money(income.Sum(i => i.Amount))];

        vm.Highlights["Lots"] = total.ToString();
        vm.Highlights["Occupancy"] = total == 0 ? "-" : (used * 100m / total).ToString("0") + "%";
        vm.Highlights["Active rentals"] = sR.Sum().ToString("0");
        vm.Highlights["Rental income"] = "RM " + Money(income.Sum(i => i.Amount));
        return vm;
    }

    // FR-12.5: collected, outstanding and overdue by month and invoice type.
    private async Task<ReportVM> PaymentsAsync(DateOnly from, DateOnly to)
    {
        var start = from.ToDateTime(TimeOnly.MinValue); var end = to.ToDateTime(TimeOnly.MaxValue);
        var invoices = await db.Invoices.Where(i => i.IssuedAt >= start && i.IssuedAt <= end && i.Status != InvoiceStatus.Cancelled)
            .Select(i => new { i.IssuedAt, i.Type, i.Amount, i.Status }).ToListAsync();
        var collected = await db.Payments.Where(p => p.PaidAt >= start && p.PaidAt <= end)
            .Select(p => new { p.PaidAt, p.Amount, p.Invoice.Type }).ToListAsync();

        var vm = new ReportVM
        {
            Key = "payments", Title = "Payment summary", From = from, To = to,
            Headers = ["Month", "Invoice type", "Invoiced (RM)", "Collected (RM)", "Outstanding (RM)", "Overdue (RM)"]
        };
        var sC = new List<decimal>(); var sO = new List<decimal>(); var sD = new List<decimal>();
        for (var m = new DateTime(from.Year, from.Month, 1); m <= end; m = m.AddMonths(1))
        {
            bool InMonth(DateTime d) => d.Year == m.Year && d.Month == m.Month;
            var mi = invoices.Where(i => InMonth(i.IssuedAt)).ToList();
            var mc = collected.Where(p => InMonth(p.PaidAt)).ToList();
            foreach (var type in Lists.InvoiceTypes)
            {
                var ti = mi.Where(i => i.Type == type).ToList();
                var tc = mc.Where(p => p.Type == type).ToList();
                if (ti.Count == 0 && tc.Count == 0) continue;
                vm.Rows.Add([m.ToString("MMM yyyy"), type, Money(ti.Sum(i => i.Amount)), Money(tc.Sum(p => p.Amount)),
                    Money(ti.Where(i => i.Status == InvoiceStatus.Unpaid).Sum(i => i.Amount)), Money(ti.Where(i => i.Status == InvoiceStatus.Overdue).Sum(i => i.Amount))]);
            }
            vm.ChartLabels.Add(m.ToString("MMM yyyy"));
            sC.Add(mc.Sum(p => p.Amount));
            sO.Add(mi.Where(i => i.Status == InvoiceStatus.Unpaid).Sum(i => i.Amount));
            sD.Add(mi.Where(i => i.Status == InvoiceStatus.Overdue).Sum(i => i.Amount));
        }
        vm.Series = [new("Collected", sC), new("Outstanding", sO), new("Overdue", sD)];
        vm.Footer = ["Total", "", Money(invoices.Sum(i => i.Amount)), Money(sC.Sum()), Money(sO.Sum()), Money(sD.Sum())];

        vm.Highlights["Invoiced"] = "RM " + Money(invoices.Sum(i => i.Amount));
        vm.Highlights["Collected"] = "RM " + Money(sC.Sum());
        vm.Highlights["Outstanding"] = "RM " + Money(sO.Sum());
        vm.Highlights["Overdue"] = "RM " + Money(sD.Sum());
        return vm;
    }

    public static byte[] ToCsv(ReportVM vm)
    {
        static string Cell(string s) => s.Contains(',') || s.Contains('"') ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
        var sb = new StringBuilder();
        sb.AppendLine($"{vm.Title},{vm.From:yyyy-MM-dd} to {vm.To:yyyy-MM-dd}");
        sb.AppendLine(string.Join(",", vm.Headers.Select(Cell)));
        foreach (var row in vm.Rows) sb.AppendLine(string.Join(",", row.Select(Cell)));
        if (vm.Footer != null) sb.AppendLine(string.Join(",", vm.Footer.Select(Cell)));
        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
    }
}

using CondoCare.Models;
using CondoCare.Services;
using CondoCare.ViewModels.Billing;
using CondoCare.ViewModels.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Controllers;

// Module 11: Billing and payment (PIC: Chan).
public class BillingController(CondoCareContext db, InvoiceService invoices, PaymentService payments, PdfService pdf, ILogger<BillingController> logger) : BaseController
{
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    // Residents may open only the invoices of their own unit (Section 8.4).
    private async Task<Invoice?> LoadAsync(int id)
    {
        var invoice = await invoices.WithDetails().FirstOrDefaultAsync(i => i.InvoiceId == id);
        if (invoice == null) return null;
        if (User.IsInRole(Roles.Admin)) return invoice;
        return User.IsInRole(Roles.Resident) && invoice.UnitId == CurrentUnitId ? invoice : null;
    }

    // ================= Resident (FR-11.3 to FR-11.5) =================

    [Authorize(Roles = Roles.Resident)]
    public async Task<IActionResult> Mine(string? status, int page = 1)
    {
        await invoices.FlagOverdueAsync();
        var query = db.Invoices.Where(i => i.UnitId == CurrentUnitId);
        if (!string.IsNullOrEmpty(status)) query = query.Where(i => i.Status == status);
        ViewBag.Status = status;
        ViewBag.Outstanding = await db.Invoices.Where(i => i.UnitId == CurrentUnitId && InvoiceStatus.Outstanding.Contains(i.Status)).SumAsync(i => (decimal?)i.Amount) ?? 0;
        return View(await PagedList<Invoice>.CreateAsync(query.OrderBy(i => i.Status == InvoiceStatus.Overdue ? 0 : i.Status == InvoiceStatus.Unpaid ? 1 : 2).ThenByDescending(i => i.IssuedAt), page));
    }

    [Authorize(Roles = Roles.Resident + "," + Roles.Admin)]
    public async Task<IActionResult> Details(int id)
    {
        var invoice = await LoadAsync(id);
        return invoice == null ? NotFound() : View(invoice);
    }

    [Authorize(Roles = Roles.Resident)]
    public async Task<IActionResult> Pay(int id)
    {
        var invoice = await LoadAsync(id);
        if (invoice == null) return NotFound();
        if (!InvoiceStatus.Outstanding.Contains(invoice.Status)) { Error("This invoice is not waiting for payment."); return RedirectToAction(nameof(Details), new { id }); }
        ViewBag.StripeReady = payments.IsConfigured;
        return View(invoice);
    }

    // AF-14: Stripe Checkout (test mode).
    [Authorize(Roles = Roles.Resident), HttpPost]
    public async Task<IActionResult> Checkout(int id)
    {
        var invoice = await LoadAsync(id);
        if (invoice == null) return NotFound();
        if (!InvoiceStatus.Outstanding.Contains(invoice.Status)) { Error("This invoice is not waiting for payment."); return RedirectToAction(nameof(Details), new { id }); }
        if (!payments.IsConfigured) return RedirectToAction(nameof(Pay), new { id });

        try
        {
            string url = await payments.CreateCheckoutAsync(invoice, BaseUrl + Url.Action(nameof(Success), new { id }), BaseUrl + Url.Action(nameof(Pay), new { id }));
            return Redirect(url);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Stripe checkout failed for invoice {Id}", id);
            Error("The payment gateway is not available right now. Please try again later.");
            return RedirectToAction(nameof(Pay), new { id });
        }
    }

    // Stripe returns here after payment. The session is verified with Stripe before the payment is recorded.
    [Authorize(Roles = Roles.Resident)]
    public async Task<IActionResult> Success(int id, string session_id)
    {
        var invoice = await LoadAsync(id);
        if (invoice == null) return NotFound();
        if (invoice.Status == InvoiceStatus.Paid) return RedirectToAction(nameof(Details), new { id });

        try
        {
            var paid = await payments.GetPaidSessionAsync(session_id);
            if (paid == null || paid.Value.InvoiceId != id || paid.Value.Amount != invoice.Amount)
            {
                Error("The payment was not completed.");
                return RedirectToAction(nameof(Pay), new { id });
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Stripe session check failed for invoice {Id}", id);
            Error("We could not confirm the payment with Stripe. Please contact the management office.");
            return RedirectToAction(nameof(Details), new { id });
        }

        await PayAsync(invoice);
        return RedirectToAction(nameof(Details), new { id });
    }

    // Simulated test checkout, used only when no Stripe test key is configured.
    [Authorize(Roles = Roles.Resident), HttpPost]
    public async Task<IActionResult> PayTest(int id)
    {
        if (payments.IsConfigured) return BadRequest();
        var invoice = await LoadAsync(id);
        if (invoice == null) return NotFound();
        if (!InvoiceStatus.Outstanding.Contains(invoice.Status)) { Error("This invoice is not waiting for payment."); return RedirectToAction(nameof(Details), new { id }); }
        await PayAsync(invoice);
        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task PayAsync(Invoice invoice)
    {
        if (invoice.PayerId == null)
        {
            invoice.PayerId = CurrentUserId;
            await db.SaveChangesAsync();
        }
        var payment = await invoices.RecordPaymentAsync(invoice.InvoiceId, "Online");
        if (payment == null) Error("This invoice has already been paid.");
        else Success($"Payment of RM {payment.Amount:N2} received. Receipt {payment.ReceiptNo} has been emailed to you.");
    }

    [Authorize(Roles = Roles.Resident)]
    public async Task<IActionResult> Receipts(int page = 1) =>
        View(await PagedList<Payment>.CreateAsync(db.Payments.Include(p => p.Invoice)
            .Where(p => p.Invoice.UnitId == CurrentUnitId).OrderByDescending(p => p.PaidAt), page));

    // AF-15: PDF invoice and receipt.
    [Authorize(Roles = Roles.Resident + "," + Roles.Admin)]
    public async Task<IActionResult> InvoicePdf(int id)
    {
        var invoice = await LoadAsync(id);
        return invoice == null ? NotFound() : File(pdf.Invoice(invoice), "application/pdf", $"{invoice.InvoiceNo}.pdf");
    }

    [Authorize(Roles = Roles.Resident + "," + Roles.Admin)]
    public async Task<IActionResult> ReceiptPdf(int id)
    {
        var payment = await db.Payments.FirstOrDefaultAsync(p => p.PaymentId == id);
        if (payment == null) return NotFound();
        var invoice = await LoadAsync(payment.InvoiceId);
        if (invoice == null) return NotFound();
        payment.Invoice = invoice;
        return File(pdf.Receipt(payment), "application/pdf", $"{payment.ReceiptNo}.pdf");
    }

    // ================= Admin (FR-11.1, FR-11.5 to FR-11.7) =================

    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Index(string? status, string? type, int? unitId, string? search, int page = 1)
    {
        await invoices.FlagOverdueAsync();
        var query = db.Invoices.Include(i => i.Unit).Include(i => i.Payer).AsQueryable();
        if (!string.IsNullOrEmpty(status)) query = query.Where(i => i.Status == status);
        if (!string.IsNullOrEmpty(type)) query = query.Where(i => i.Type == type);
        if (unitId != null) query = query.Where(i => i.UnitId == unitId);
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(i => i.InvoiceNo.Contains(search) || (i.Payer != null && i.Payer.Name.Contains(search)));

        ViewBag.Status = status; ViewBag.Type = type; ViewBag.Search = search;
        ViewBag.Units = new SelectList(await db.Units.OrderBy(u => u.UnitNo).ToListAsync(), "UnitId", "UnitNo", unitId);
        return View(await PagedList<Invoice>.CreateAsync(query.OrderByDescending(i => i.IssuedAt), page, 15));
    }

    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Generate()
    {
        ViewBag.UnitCount = await db.Units.CountAsync();
        return View(new BatchInvoiceVM { Amount = 250, DueDate = Today.AddDays(14) });
    }

    // Monthly maintenance fees for all units in one batch. Units already billed this month are skipped.
    [Authorize(Roles = Roles.Admin), HttpPost]
    public async Task<IActionResult> Generate(BatchInvoiceVM vm)
    {
        if (vm.DueDate <= Today) ModelState.AddModelError(nameof(vm.DueDate), "Due date must be after the issue date (today).");
        if (!ModelState.IsValid) { ViewBag.UnitCount = await db.Units.CountAsync(); return View(vm); }

        var monthStart = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1);
        var billed = (await db.Invoices.Where(i => i.Type == "Maintenance" && i.IssuedAt >= monthStart && i.Status != InvoiceStatus.Cancelled)
            .Select(i => i.UnitId).ToListAsync()).ToHashSet();
        var units = await db.Units.Include(u => u.Users).OrderBy(u => u.UnitNo).ToListAsync();

        int created = 0;
        foreach (var unit in units.Where(u => !billed.Contains(u.UnitId)))
        {
            var owner = unit.Users.FirstOrDefault(u => u.ResidentType == "Owner" && u.Status == "Active");
            await invoices.CreateAsync("Maintenance", unit.UnitId, owner?.UserId, vm.Amount!.Value, vm.DueDate!.Value);
            created++;
        }
        Success(created == 0 ? "Every unit already has a maintenance invoice for this month." : $"{created} maintenance invoice(s) generated for {DateTime.Now:MMMM yyyy}. {billed.Count} unit(s) were already billed.");
        return RedirectToAction(nameof(Index), new { type = "Maintenance" });
    }

    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Create()
    {
        ViewBag.Units = new SelectList(await db.Units.OrderBy(u => u.UnitNo).ToListAsync(), "UnitId", "UnitNo");
        return View(new InvoiceVM { DueDate = Today.AddDays(14) });
    }

    [Authorize(Roles = Roles.Admin), HttpPost]
    public async Task<IActionResult> Create(InvoiceVM vm)
    {
        if (vm.DueDate <= Today) ModelState.AddModelError(nameof(vm.DueDate), "Due date must be after the issue date (today).");
        var unit = await db.Units.Include(u => u.Users).FirstOrDefaultAsync(u => u.UnitId == vm.UnitId);
        if (unit == null) ModelState.AddModelError(nameof(vm.UnitId), "Choose a valid unit.");
        if (!ModelState.IsValid)
        {
            ViewBag.Units = new SelectList(await db.Units.OrderBy(u => u.UnitNo).ToListAsync(), "UnitId", "UnitNo", vm.UnitId);
            return View(vm);
        }

        var owner = unit!.Users.FirstOrDefault(u => u.ResidentType == "Owner" && u.Status == "Active");
        var invoice = await invoices.CreateAsync(vm.Type, unit.UnitId, owner?.UserId, vm.Amount!.Value, vm.DueDate!.Value);
        Success($"Invoice {invoice.InvoiceNo} issued to {unit.UnitNo}.");
        return RedirectToAction(nameof(Details), new { id = invoice.InvoiceId });
    }

    // FR-11.6: overdue list by unit.
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Overdue()
    {
        await invoices.FlagOverdueAsync();
        var overdue = await db.Invoices.Include(i => i.Unit).ThenInclude(u => u.Users).Where(i => i.Status == InvoiceStatus.Overdue).ToListAsync();
        var byUnit = overdue.GroupBy(i => i.Unit).Select(g => new OverdueUnitVM
        {
            UnitNo = g.Key.UnitNo,
            Owner = g.Key.Users.FirstOrDefault(u => u.ResidentType == "Owner")?.Name,
            Count = g.Count(), Total = g.Sum(i => i.Amount), OldestDue = g.Min(i => i.DueDate),
            Invoices = [.. g.OrderBy(i => i.DueDate)]
        }).OrderByDescending(x => x.Total).ToList();
        return View(byUnit);
    }

    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Payments(PaymentFilterVM filter, int page = 1)
    {
        var query = db.Payments.Include(p => p.Invoice).ThenInclude(i => i.Unit).Include(p => p.Invoice).ThenInclude(i => i.Payer).AsQueryable();
        if (filter.From != null) { var from = filter.From.Value.ToDateTime(TimeOnly.MinValue); query = query.Where(p => p.PaidAt >= from); }
        if (filter.To != null) { var to = filter.To.Value.ToDateTime(TimeOnly.MaxValue); query = query.Where(p => p.PaidAt <= to); }
        if (!string.IsNullOrEmpty(filter.Method)) query = query.Where(p => p.Method == filter.Method);
        if (!string.IsNullOrWhiteSpace(filter.Search)) query = query.Where(p => p.ReceiptNo.Contains(filter.Search) || p.Invoice.InvoiceNo.Contains(filter.Search) || p.Invoice.Unit.UnitNo.Contains(filter.Search));
        ViewBag.Filter = filter;
        ViewBag.Total = await query.SumAsync(p => (decimal?)p.Amount) ?? 0;
        return View(await PagedList<Payment>.CreateAsync(query.OrderByDescending(p => p.PaidAt), page, 15));
    }

    [Authorize(Roles = Roles.Admin), HttpPost]
    public async Task<IActionResult> RecordOffline(int id)
    {
        var payment = await invoices.RecordPaymentAsync(id, "Offline");
        if (payment == null) Error("Only unpaid or overdue invoices can be paid.");
        else Success($"Offline payment recorded. Receipt {payment.ReceiptNo}.");
        return RedirectToAction(nameof(Details), new { id });
    }

    [Authorize(Roles = Roles.Admin), HttpPost]
    public async Task<IActionResult> Cancel(int id)
    {
        var invoice = await db.Invoices.FindAsync(id);
        if (invoice == null) return NotFound();
        if (!InvoiceStatus.Outstanding.Contains(invoice.Status)) { Error("Only unpaid or overdue invoices can be cancelled. A paid invoice can only be refunded."); return RedirectToAction(nameof(Details), new { id }); }
        invoice.Status = InvoiceStatus.Cancelled;
        await db.SaveChangesAsync();
        Success($"Invoice {invoice.InvoiceNo} cancelled.");
        return RedirectToAction(nameof(Details), new { id });
    }

    // BR-12: a paid booking fee is refunded when the booking is cancelled before the cut-off or rejected.
    // It is forfeited on no-show or late cancellation, so those cannot be refunded.
    [Authorize(Roles = Roles.Admin), HttpPost]
    public async Task<IActionResult> Refund(int id)
    {
        var invoice = await db.Invoices.Include(i => i.Booking).FirstOrDefaultAsync(i => i.InvoiceId == id);
        if (invoice == null) return NotFound();
        if (invoice.Status != InvoiceStatus.Paid) { Error("Only a paid invoice can be refunded."); return RedirectToAction(nameof(Details), new { id }); }
        if (invoice.Booking?.Status is BookingStatus.NoShow or BookingStatus.Completed)
        {
            Error("The fee of a completed or no-show booking is not refundable (BR-12).");
            return RedirectToAction(nameof(Details), new { id });
        }
        invoice.Status = InvoiceStatus.Refunded;
        await db.SaveChangesAsync();
        Success($"Invoice {invoice.InvoiceNo} marked as refunded.");
        return RedirectToAction(nameof(Details), new { id });
    }
}

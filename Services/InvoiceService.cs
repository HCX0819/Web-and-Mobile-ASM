using CondoCare.Models;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Services;

// Module 11: one place that creates invoices, records payments and applies the side effects
// on the linked booking, parking rental or service request (FR-5.7, FR-7.10, FR-9.5, FR-11.2).
public class InvoiceService(CondoCareContext db, PdfService pdf, EmailService email, BookingPassService passes,
    NotificationService notify, ILogger<InvoiceService> logger)
{
    public static string Describe(Invoice i) => i.Type switch
    {
        "Booking" when i.Booking != null => $"Facility booking: {i.Booking.Facility?.Name} on {i.Booking.Date:dd MMM yyyy} {i.Booking.StartTime:h:mm tt}-{i.Booking.EndTime:h:mm tt}",
        "Parking" when i.ParkingRental != null => $"Parking rental: lot {i.ParkingRental.ParkingLot?.Zone}-{i.ParkingRental.ParkingLot?.LotNo}, {i.ParkingRental.StartDate:dd MMM yyyy} to {i.ParkingRental.EndDate:dd MMM yyyy}",
        "Service" when i.ServiceRequest != null => $"Service: {i.ServiceRequest.Service?.Name} on {i.ServiceRequest.PreferredDate:dd MMM yyyy}",
        "Maintenance" => $"Maintenance fee for {i.IssuedAt:MMMM yyyy}",
        "Booking" => "Facility booking",
        "Parking" => "Parking rental",
        "Service" => "Service request",
        _ => "Miscellaneous charge"
    };

    public IQueryable<Invoice> WithDetails() => db.Invoices
        .Include(i => i.Unit).Include(i => i.Payer)
        .Include(i => i.Booking).ThenInclude(b => b!.Facility)
        .Include(i => i.ParkingRental).ThenInclude(r => r!.ParkingLot)
        .Include(i => i.ServiceRequest).ThenInclude(s => s!.Service)
        .Include(i => i.Payments);

    private async Task<string> NextNumberAsync(string prefix, IQueryable<string> existing)
    {
        string start = $"{prefix}-{DateTime.Now:yyyyMM}-";
        var numbers = await existing.Where(n => n.StartsWith(start)).ToListAsync();
        int next = numbers.Select(n => int.TryParse(n[start.Length..], out int x) ? x : 0).DefaultIfEmpty(0).Max() + 1;
        return start + next.ToString("D4");
    }

    public Task<string> NextInvoiceNoAsync() => NextNumberAsync("INV", db.Invoices.Select(i => i.InvoiceNo));
    public Task<string> NextReceiptNoAsync() => NextNumberAsync("RCP", db.Payments.Select(p => p.ReceiptNo));

    // Creates and saves an invoice. Exactly one of booking, rental or request may be linked.
    public async Task<Invoice> CreateAsync(string type, int unitId, int? payerId, decimal amount, DateOnly dueDate,
        int? bookingId = null, int? rentalId = null, int? serviceRequestId = null, bool sendEmail = true)
    {
        var invoice = new Invoice
        {
            InvoiceNo = await NextInvoiceNoAsync(),
            Type = type, UnitId = unitId, PayerId = payerId, Amount = amount,
            IssuedAt = DateTime.Now, DueDate = dueDate, Status = InvoiceStatus.Unpaid,
            BookingId = bookingId, ParkingRentalId = rentalId, ServiceRequestId = serviceRequestId
        };
        db.Invoices.Add(invoice);
        await db.SaveChangesAsync();

        if (sendEmail) await SendInvoiceEmailAsync(invoice.InvoiceId);
        if (payerId is int pid)
            await notify.ToUserAsync(pid, "New invoice", $"{invoice.InvoiceNo}: RM {amount:N2} due {dueDate:dd MMM}", "/Billing/Details/" + invoice.InvoiceId);
        return invoice;
    }

    // Records a payment for an outstanding invoice and applies the side effects.
    // The amount is always taken from the invoice, never from the form (Section 8.4).
    public async Task<Payment?> RecordPaymentAsync(int invoiceId, string method)
    {
        var invoice = await db.Invoices
            .Include(i => i.Booking).Include(i => i.ParkingRental)
            .FirstOrDefaultAsync(i => i.InvoiceId == invoiceId);
        if (invoice == null || !InvoiceStatus.Outstanding.Contains(invoice.Status)) return null;

        var payment = new Payment
        {
            InvoiceId = invoice.InvoiceId, Amount = invoice.Amount, Method = method,
            PaidAt = DateTime.Now, ReceiptNo = await NextReceiptNoAsync()
        };
        db.Payments.Add(payment);
        invoice.Status = InvoiceStatus.Paid;

        bool confirmBooking = false;
        if (invoice.Booking is { Status: BookingStatus.PendingPayment } booking)
        {
            booking.Status = BookingStatus.Confirmed;
            confirmBooking = true;
        }
        if (invoice.ParkingRental is { Status: RentalStatus.Approved } rental)
            rental.Status = RentalStatus.Active;

        await db.SaveChangesAsync();

        await SendReceiptEmailAsync(payment.PaymentId);
        if (confirmBooking) await passes.SendAsync(invoice.BookingId!.Value);
        return payment;
    }

    // Booking cancelled or rejected (BR-12): an unpaid invoice is cancelled, a paid one is refunded.
    // When forfeit is true (late cancellation or no-show), a paid fee is kept.
    public async Task SettleBookingInvoicesAsync(int bookingId, bool forfeit)
    {
        var invoices = await db.Invoices.Where(i => i.BookingId == bookingId).ToListAsync();
        foreach (var i in invoices)
        {
            if (InvoiceStatus.Outstanding.Contains(i.Status)) i.Status = InvoiceStatus.Cancelled;
            else if (i.Status == InvoiceStatus.Paid && !forfeit) i.Status = InvoiceStatus.Refunded;
        }
        await db.SaveChangesAsync();
    }

    // Cancels any unpaid invoice linked to a cancelled service request or rejected rental.
    public async Task CancelOutstandingAsync(int? serviceRequestId = null, int? rentalId = null)
    {
        var invoices = await db.Invoices
            .Where(i => (serviceRequestId != null && i.ServiceRequestId == serviceRequestId) || (rentalId != null && i.ParkingRentalId == rentalId))
            .Where(i => InvoiceStatus.Outstanding.Contains(i.Status))
            .ToListAsync();
        invoices.ForEach(i => i.Status = InvoiceStatus.Cancelled);
        await db.SaveChangesAsync();
    }

    // FR-11.6: unpaid invoices past their due date become Overdue. Returns the number flagged.
    public async Task<int> FlagOverdueAsync()
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        return await db.Invoices
            .Where(i => i.Status == InvoiceStatus.Unpaid && i.DueDate < today)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.Status, InvoiceStatus.Overdue));
    }

    public async Task SendInvoiceEmailAsync(int invoiceId)
    {
        try
        {
            var invoice = await WithDetails().FirstAsync(i => i.InvoiceId == invoiceId);
            var to = invoice.Payer ?? await db.Users.FirstOrDefaultAsync(u => u.UnitId == invoice.UnitId && u.ResidentType == "Owner" && u.Status == "Active");
            if (to == null) return;
            await email.SendAsync(to.Email, to.Name, $"Invoice {invoice.InvoiceNo}",
                $"<p>Dear {System.Net.WebUtility.HtmlEncode(to.Name)},</p><p>A new invoice of <b>RM {invoice.Amount:N2}</b> has been issued for unit {invoice.Unit.UnitNo}.</p>" +
                $"<p>{System.Net.WebUtility.HtmlEncode(Describe(invoice))}<br>Due date: <b>{invoice.DueDate:dd MMM yyyy}</b></p><p>The invoice is attached as a PDF.</p>",
                new EmailAttachment($"{invoice.InvoiceNo}.pdf", pdf.Invoice(invoice), "application/pdf"));
        }
        catch (Exception ex) { logger.LogError(ex, "Invoice email failed for {Id}", invoiceId); }
    }

    public async Task SendReceiptEmailAsync(int paymentId)
    {
        try
        {
            var payment = await db.Payments
                .Include(p => p.Invoice).ThenInclude(i => i.Unit)
                .Include(p => p.Invoice).ThenInclude(i => i.Payer)
                .Include(p => p.Invoice).ThenInclude(i => i.Booking).ThenInclude(b => b!.Facility)
                .Include(p => p.Invoice).ThenInclude(i => i.ParkingRental).ThenInclude(r => r!.ParkingLot)
                .Include(p => p.Invoice).ThenInclude(i => i.ServiceRequest).ThenInclude(s => s!.Service)
                .FirstAsync(p => p.PaymentId == paymentId);
            var invoice = payment.Invoice;
            var to = invoice.Payer ?? await db.Users.FirstOrDefaultAsync(u => u.UnitId == invoice.UnitId && u.ResidentType == "Owner" && u.Status == "Active");
            if (to == null) return;
            await email.SendAsync(to.Email, to.Name, $"Receipt {payment.ReceiptNo}",
                $"<p>Dear {System.Net.WebUtility.HtmlEncode(to.Name)},</p><p>We have received <b>RM {payment.Amount:N2}</b> for invoice {invoice.InvoiceNo}. Thank you.</p><p>Your receipt is attached as a PDF.</p>",
                new EmailAttachment($"{payment.ReceiptNo}.pdf", pdf.Receipt(payment), "application/pdf"));
        }
        catch (Exception ex) { logger.LogError(ex, "Receipt email failed for {Id}", paymentId); }
    }
}

using CondoCare.Models;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Services;

// AF-6: QR e-pass by email and PDF for a confirmed booking.
public class BookingPassService(CondoCareContext db, QrService qr, PdfService pdf, EmailService email, ILogger<BookingPassService> logger)
{
    public async Task<byte[]?> GetPdfAsync(int bookingId)
    {
        var booking = await Load(bookingId);
        if (booking == null) return null;
        return pdf.BookingPass(booking, qr.GeneratePng(QrService.BookingPayload(booking.BookingId)));
    }

    public async Task SendAsync(int bookingId)
    {
        try
        {
            var booking = await Load(bookingId);
            if (booking == null || booking.Status != BookingStatus.Confirmed) return;
            byte[] file = pdf.BookingPass(booking, qr.GeneratePng(QrService.BookingPayload(booking.BookingId)));
            await email.SendAsync(booking.User.Email, booking.User.Name, $"Booking confirmed: {booking.Facility.Name}",
                $"<p>Dear {System.Net.WebUtility.HtmlEncode(booking.User.Name)},</p><p>Your booking is confirmed.</p>" +
                $"<p><b>{System.Net.WebUtility.HtmlEncode(booking.Facility.Name)}</b><br>{booking.Date:dddd, dd MMM yyyy}<br>{booking.StartTime:h:mm tt} - {booking.EndTime:h:mm tt}</p>" +
                "<p>Your e-pass with the QR code is attached. Please show it at the facility.</p>",
                new EmailAttachment($"EPass-B{booking.BookingId:D5}.pdf", file, "application/pdf"));
        }
        catch (Exception ex) { logger.LogError(ex, "E-pass email failed for booking {Id}", bookingId); }
    }

    private Task<Booking?> Load(int bookingId) => db.Bookings
        .Include(b => b.Facility).Include(b => b.User).ThenInclude(u => u.Unit)
        .FirstOrDefaultAsync(b => b.BookingId == bookingId);
}

using CondoCare.Models;
using CondoCare.Services;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Jobs;

// AF-12: runs once a day. Ends rentals whose end date has passed (BR-17), which frees the lot
// for new rentals, and emails renters 3 days before their rental ends.
public class RentalExpiryJob(IServiceScopeFactory scopes, ILogger<RentalExpiryJob> logger) : ScheduledJob(scopes, logger)
{
    protected override TimeSpan Interval => TimeSpan.FromDays(1);

    protected override async Task RunAsync(IServiceProvider services, CancellationToken token)
    {
        var db = services.GetRequiredService<CondoCareContext>();
        var email = services.GetRequiredService<EmailService>();
        var invoices = services.GetRequiredService<InvoiceService>();
        var today = DateOnly.FromDateTime(DateTime.Now);

        // End active rentals, and approved rentals that were never paid, once the end date has passed.
        var ended = await db.Rentals()
            .Where(r => (r.Status == RentalStatus.Active || r.Status == RentalStatus.Approved) && r.EndDate < today)
            .ToListAsync(token);
        foreach (var r in ended)
        {
            if (r.Status == RentalStatus.Approved) await invoices.CancelOutstandingAsync(rentalId: r.ParkingRentalId);
            r.Status = RentalStatus.Ended;
        }
        await db.SaveChangesAsync(token);

        var reminders = await db.Rentals()
            .Where(r => r.Status == RentalStatus.Active && r.EndDate == today.AddDays(3))
            .ToListAsync(token);
        foreach (var r in reminders)
        {
            await email.SendAsync(r.Renter.Email, r.Renter.Name, "Your parking rental ends in 3 days",
                $"<p>Dear {System.Net.WebUtility.HtmlEncode(r.Renter.Name)},</p><p>Your rental of parking lot <b>{r.ParkingLot.Zone}-{r.ParkingLot.LotNo}</b> ends on <b>{r.EndDate:dd MMM yyyy}</b>.</p>" +
                "<p>If you would like to continue, please submit a new rental request in CondoCare.</p>");
        }
        logger.LogInformation("Rental expiry: {Ended} ended, {Reminded} reminded", ended.Count, reminders.Count);
    }
}

internal static class RentalQuery
{
    public static IQueryable<ParkingRental> Rentals(this CondoCareContext db) =>
        db.ParkingRentals.Include(r => r.Renter).Include(r => r.ParkingLot);
}

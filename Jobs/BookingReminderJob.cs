using CondoCare.Models;
using CondoCare.Services;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Jobs;

// AF-8: runs every hour and emails confirmed bookings that start 24 to 25 hours later,
// so each booking gets exactly one reminder.
public class BookingReminderJob(IServiceScopeFactory scopes, ILogger<BookingReminderJob> logger) : ScheduledJob(scopes, logger)
{
    protected override TimeSpan Interval => TimeSpan.FromHours(1);

    protected override async Task RunAsync(IServiceProvider services, CancellationToken token)
    {
        var db = services.GetRequiredService<CondoCareContext>();
        var email = services.GetRequiredService<EmailService>();

        var from = DateTime.Now.AddHours(24);
        var to = from.AddHours(1);
        var fromDate = DateOnly.FromDateTime(from);
        var toDate = DateOnly.FromDateTime(to);

        var candidates = await db.Bookings
            .Include(b => b.Facility).Include(b => b.User)
            .Where(b => b.Status == BookingStatus.Confirmed && b.Date >= fromDate && b.Date <= toDate)
            .ToListAsync(token);

        foreach (var b in candidates.Where(b => BookingService.StartOf(b) >= from && BookingService.StartOf(b) < to))
        {
            await email.SendAsync(b.User.Email, b.User.Name, $"Reminder: {b.Facility.Name} tomorrow",
                $"<p>Dear {System.Net.WebUtility.HtmlEncode(b.User.Name)},</p><p>This is a reminder of your booking:</p>" +
                $"<p><b>{System.Net.WebUtility.HtmlEncode(b.Facility.Name)}</b><br>{b.Date:dddd, dd MMM yyyy}<br>{b.StartTime:h:mm tt} - {b.EndTime:h:mm tt}</p>" +
                "<p>Please bring your e-pass. If you can no longer attend, please let the management office know.</p>");
        }
        if (candidates.Count > 0) logger.LogInformation("Booking reminders checked: {Count} candidates", candidates.Count);
    }
}

using CondoCare.Models;
using CondoCare.Services;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Jobs;

// Runs every hour: flags unpaid invoices past their due date as Overdue (FR-11.6, BR-18)
// and expires visitor passes whose visit date has passed without a check-in.
public class OverdueFlagJob(IServiceScopeFactory scopes, ILogger<OverdueFlagJob> logger) : ScheduledJob(scopes, logger)
{
    protected override TimeSpan Interval => TimeSpan.FromHours(1);

    protected override async Task RunAsync(IServiceProvider services, CancellationToken token)
    {
        var db = services.GetRequiredService<CondoCareContext>();
        int overdue = await services.GetRequiredService<InvoiceService>().FlagOverdueAsync();

        var today = DateOnly.FromDateTime(DateTime.Now);
        int expired = await db.VisitorPasses
            .Where(v => v.Status == VisitorStatus.Registered && v.VisitDate < today)
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.Status, VisitorStatus.Expired), token);

        if (overdue + expired > 0)
            logger.LogInformation("Flagged {Overdue} overdue invoices and {Expired} expired visitor passes", overdue, expired);
    }
}

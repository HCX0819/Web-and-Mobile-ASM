using CondoCare.Models;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Services;

public record SlotInfo(TimeOnly Start, TimeOnly End, string State, string? Note);

// Module 5 business rules: clash checking, operating hours, blocked slots, daily limit (BR-04 to BR-07)
// and the booking status flow (FR-5.5 to FR-5.7).
public class BookingService(CondoCareContext db, InvoiceService invoices, BookingPassService passes, NotificationService notify)
{
    public const int CancelCutoffHours = 24;
    public const int MaxDaysAhead = 30;
    public const int MaxHoursPerBooking = 2;

    private static bool Overlaps(TimeOnly s1, TimeOnly e1, TimeOnly s2, TimeOnly e2) => s1 < e2 && s2 < e1;

    public static DateTime StartOf(Booking b) => b.Date.ToDateTime(b.StartTime);

    public static bool CanCancel(Booking b) =>
        (b.Status is BookingStatus.PendingApproval or BookingStatus.PendingPayment or BookingStatus.Confirmed)
        && StartOf(b) >= DateTime.Now.AddHours(CancelCutoffHours);

    // AF-5: hourly slots of one facility on one date, for the AJAX calendar.
    public async Task<List<SlotInfo>> GetScheduleAsync(Facility facility, DateOnly date, int? currentUserId)
    {
        var bookings = await db.Bookings
            .Where(b => b.FacilityId == facility.FacilityId && b.Date == date && BookingStatus.Active.Contains(b.Status))
            .Select(b => new { b.StartTime, b.EndTime, b.UserId, b.Status }).ToListAsync();
        var blocked = await db.BlockedSlots
            .Where(s => s.FacilityId == facility.FacilityId && s.Date == date)
            .Select(s => new { s.StartTime, s.EndTime, s.Reason }).ToListAsync();

        var slots = new List<SlotInfo>();
        var now = DateTime.Now;
        for (var t = facility.OpenTime; t < facility.CloseTime; t = t.AddHours(1))
        {
            var end = t.AddHours(1) > facility.CloseTime || t.AddHours(1) < t ? facility.CloseTime : t.AddHours(1);
            var block = blocked.FirstOrDefault(s => Overlaps(t, end, s.StartTime, s.EndTime));
            var booking = bookings.FirstOrDefault(b => Overlaps(t, end, b.StartTime, b.EndTime));

            if (date.ToDateTime(t) < now) slots.Add(new SlotInfo(t, end, "past", null));
            else if (block != null) slots.Add(new SlotInfo(t, end, "blocked", block.Reason));
            else if (booking != null) slots.Add(new SlotInfo(t, end, booking.UserId == currentUserId ? "mine" : "booked", StatusFlow.Label(booking.Status)));
            else slots.Add(new SlotInfo(t, end, "free", null));
            if (end == facility.CloseTime) break;
        }
        return slots;
    }

    // Returns the list of rule violations for a requested booking (custom validation, FR-5.2 and FR-5.3).
    public async Task<List<string>> ValidateAsync(Facility facility, int userId, DateOnly date, TimeOnly start, TimeOnly end)
    {
        var errors = new List<string>();
        var today = DateOnly.FromDateTime(DateTime.Now);

        if (!facility.IsActive) errors.Add("This facility is not available for booking.");
        if (end <= start) errors.Add("End time must be after start time.");
        else if (end - start > TimeSpan.FromHours(MaxHoursPerBooking)) errors.Add($"A booking can be at most {MaxHoursPerBooking} hours long.");
        if (date < today || date > today.AddDays(MaxDaysAhead)) errors.Add($"Date must be between today and {MaxDaysAhead} days from today.");
        if (date.ToDateTime(start) < DateTime.Now) errors.Add("The start time has already passed.");
        if (start < facility.OpenTime || end > facility.CloseTime)
            errors.Add($"The booking must be within operating hours ({facility.OpenTime:h:mm tt} - {facility.CloseTime:h:mm tt}).");
        if (errors.Count > 0) return errors;

        bool blocked = await db.BlockedSlots.AnyAsync(s => s.FacilityId == facility.FacilityId && s.Date == date
            && s.StartTime < end && start < s.EndTime);
        if (blocked) errors.Add("The facility is closed for maintenance during this time.");

        bool clash = await db.Bookings.AnyAsync(b => b.FacilityId == facility.FacilityId && b.Date == date
            && BookingStatus.Active.Contains(b.Status) && b.StartTime < end && start < b.EndTime);
        if (clash) errors.Add("This time clashes with another booking. Please choose a free slot.");

        int mine = await db.Bookings.CountAsync(b => b.FacilityId == facility.FacilityId && b.Date == date
            && b.UserId == userId && BookingStatus.Active.Contains(b.Status));
        if (mine >= facility.MaxBookingsPerDay)
            errors.Add($"You have reached the limit of {facility.MaxBookingsPerDay} booking(s) per day for this facility.");

        return errors;
    }

    public async Task<Booking> CreateAsync(Facility facility, User user, DateOnly date, TimeOnly start, TimeOnly end)
    {
        var booking = new Booking
        {
            FacilityId = facility.FacilityId, UserId = user.UserId, Date = date, StartTime = start, EndTime = end,
            Status = facility.RequiresApproval ? BookingStatus.PendingApproval
                   : facility.Fee > 0 ? BookingStatus.PendingPayment
                   : BookingStatus.Confirmed
        };
        db.Bookings.Add(booking);
        await db.SaveChangesAsync();

        if (booking.Status == BookingStatus.PendingPayment) await CreateInvoiceAsync(booking, facility, user);
        else if (booking.Status == BookingStatus.Confirmed) await passes.SendAsync(booking.BookingId);
        else await notify.ToAdminsAsync("Booking needs approval", $"{user.Name}: {facility.Name} on {date:dd MMM}", "/Booking/Admin?status=PendingApproval");
        return booking;
    }

    private Task CreateInvoiceAsync(Booking booking, Facility facility, User user)
    {
        // Due within 3 days, but never after the booking date.
        var due = DateOnly.FromDateTime(DateTime.Now.AddDays(3));
        if (due > booking.Date) due = booking.Date;
        return invoices.CreateAsync("Booking", user.UnitId!.Value, user.UserId, facility.Fee, due, bookingId: booking.BookingId);
    }

    public async Task<string?> ApproveAsync(Booking booking)
    {
        string next = booking.Facility.Fee > 0 ? BookingStatus.PendingPayment : BookingStatus.Confirmed;
        if (!StatusFlow.CanMoveBooking(booking.Status, next)) return "Only bookings pending approval can be approved.";
        if (StartOf(booking) < DateTime.Now) return "This booking's time has already passed.";

        booking.Status = next;
        await db.SaveChangesAsync();
        if (next == BookingStatus.PendingPayment) await CreateInvoiceAsync(booking, booking.Facility, booking.User);
        else await passes.SendAsync(booking.BookingId);
        await notify.ToUserAsync(booking.UserId, "Booking approved", $"{booking.Facility.Name} on {booking.Date:dd MMM}", "/Booking/Details/" + booking.BookingId);
        return null;
    }

    public async Task<string?> RejectAsync(Booking booking, string reason)
    {
        if (!StatusFlow.CanMoveBooking(booking.Status, BookingStatus.Rejected)) return "Only bookings pending approval can be rejected.";
        booking.Status = BookingStatus.Rejected;
        booking.RejectReason = reason;
        await db.SaveChangesAsync();
        await invoices.SettleBookingInvoicesAsync(booking.BookingId, forfeit: false);
        await notify.ToUserAsync(booking.UserId, "Booking rejected", $"{booking.Facility.Name}: {reason}", "/Booking/Details/" + booking.BookingId);
        return null;
    }

    // Resident cancellation, allowed only up to 24 hours before the start (BR-07). A paid fee is refunded (BR-12).
    public async Task<string?> CancelAsync(Booking booking)
    {
        if (!CanCancel(booking))
            return $"This booking can no longer be cancelled. Cancellation closes {CancelCutoffHours} hours before the start time.";
        booking.Status = BookingStatus.Cancelled;
        await db.SaveChangesAsync();
        await invoices.SettleBookingInvoicesAsync(booking.BookingId, forfeit: false);
        return null;
    }

    // Admin marks a confirmed booking as Completed or NoShow after it has started. A no-show forfeits the fee (BR-12).
    public async Task<string?> MarkAsync(Booking booking, string status)
    {
        if (status is not (BookingStatus.Completed or BookingStatus.NoShow) || !StatusFlow.CanMoveBooking(booking.Status, status))
            return "Only confirmed bookings can be marked as completed or no-show.";
        if (StartOf(booking) > DateTime.Now) return "A booking can be marked only after its start time.";
        booking.Status = status;
        await db.SaveChangesAsync();
        return null;
    }
}

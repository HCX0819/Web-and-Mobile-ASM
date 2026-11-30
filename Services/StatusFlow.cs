using CondoCare.Models;

namespace CondoCare.Services;

// Allowed status transitions for every record with a status flow.
// Controllers call CanMove before changing a status, so invalid transitions are blocked (FR-5.6, FR-7.5).
public static class StatusFlow
{
    private static readonly Dictionary<string, string[]> Booking = new()
    {
        [BookingStatus.PendingApproval] = [BookingStatus.PendingPayment, BookingStatus.Confirmed, BookingStatus.Rejected, BookingStatus.Cancelled],
        [BookingStatus.PendingPayment] = [BookingStatus.Confirmed, BookingStatus.Cancelled],
        [BookingStatus.Confirmed] = [BookingStatus.Completed, BookingStatus.NoShow, BookingStatus.Cancelled],
    };

    private static readonly Dictionary<string, string[]> Complaint = new()
    {
        [ComplaintStatus.New] = [ComplaintStatus.Assigned, ComplaintStatus.Rejected],
        [ComplaintStatus.Assigned] = [ComplaintStatus.InProgress, ComplaintStatus.Resolved, ComplaintStatus.Rejected],
        [ComplaintStatus.InProgress] = [ComplaintStatus.Resolved],
        [ComplaintStatus.Resolved] = [ComplaintStatus.Closed, ComplaintStatus.InProgress],
    };

    private static readonly Dictionary<string, string[]> ServiceRequest = new()
    {
        [ServiceRequestStatus.Requested] = [ServiceRequestStatus.Confirmed, ServiceRequestStatus.Cancelled],
        [ServiceRequestStatus.Confirmed] = [ServiceRequestStatus.InProgress, ServiceRequestStatus.Cancelled],
        [ServiceRequestStatus.InProgress] = [ServiceRequestStatus.Completed],
    };

    private static readonly Dictionary<string, string[]> Rental = new()
    {
        [RentalStatus.Pending] = [RentalStatus.Approved, RentalStatus.Rejected],
        [RentalStatus.Approved] = [RentalStatus.Active, RentalStatus.Ended],
        [RentalStatus.Active] = [RentalStatus.Ended],
    };

    public static bool CanMoveBooking(string from, string to) => Allowed(Booking, from, to);
    public static bool CanMoveComplaint(string from, string to) => Allowed(Complaint, from, to);
    public static bool CanMoveServiceRequest(string from, string to) => Allowed(ServiceRequest, from, to);
    public static bool CanMoveRental(string from, string to) => Allowed(Rental, from, to);

    public static string[] NextComplaintStatuses(string from) => Complaint.GetValueOrDefault(from, []);
    public static string[] NextServiceRequestStatuses(string from) => ServiceRequest.GetValueOrDefault(from, []);

    private static bool Allowed(Dictionary<string, string[]> flow, string from, string to) =>
        flow.TryGetValue(from, out var next) && next.Contains(to);

    // "InProgress" -> "In Progress", for display.
    public static string Label(string status) =>
        System.Text.RegularExpressions.Regex.Replace(status, "(?<=[a-z])(?=[A-Z])", " ");
}

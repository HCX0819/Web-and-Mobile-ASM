namespace CondoCare.Models;

// Fixed lists that replace lookup tables (PRD v1.3, Section 9).
// Text columns such as Role, Status and Category take their values from here.
public static class Roles
{
    public const string Admin = "Admin";
    public const string Resident = "Resident";
    public const string Technician = "Technician";
    public const string Guard = "Guard";

    public static readonly string[] All = [Admin, Resident, Technician, Guard];
}

public static class Lists
{
    public static readonly string[] ResidentTypes = ["Owner", "Tenant"];
    public static readonly string[] UserStatuses = ["Pending", "Active", "Inactive"];

    public static readonly string[] AnnouncementCategories = ["General", "Maintenance", "Event", "Emergency"];

    public static readonly string[] FacilityCategories = ["Sports", "Function Rooms and BBQ", "Fitness", "Pool", "Recreation"];

    public static readonly string[] ComplaintCategories = ["Plumbing", "Electrical", "Cleanliness", "Security", "Lift", "Noise", "Pest Control", "Common Area", "Other"];

    public static readonly string[] PostTypes = ["Sell", "Giveaway", "Request"];

    public static readonly string[] ParkingTypes = ["Resident", "Visitor"];
    public static readonly string[] ParkingStatuses = ["Available", "Assigned", "UnderMaintenance"];

    public static readonly string[] InvoiceTypes = ["Maintenance", "Booking", "Parking", "Service", "Other"];
    public static readonly string[] InvoiceStatuses = ["Unpaid", "Paid", "Overdue", "Cancelled", "Refunded"];
}

public static class BookingStatus
{
    public const string PendingApproval = "PendingApproval";
    public const string PendingPayment = "PendingPayment";
    public const string Confirmed = "Confirmed";
    public const string Completed = "Completed";
    public const string Cancelled = "Cancelled";
    public const string Rejected = "Rejected";
    public const string NoShow = "NoShow";

    public static readonly string[] All = [PendingApproval, PendingPayment, Confirmed, Completed, Cancelled, Rejected, NoShow];

    // Bookings in these statuses hold their time slot.
    public static readonly string[] Active = [PendingApproval, PendingPayment, Confirmed, Completed];
}

public static class ComplaintStatus
{
    public const string New = "New";
    public const string Assigned = "Assigned";
    public const string InProgress = "InProgress";
    public const string Resolved = "Resolved";
    public const string Closed = "Closed";
    public const string Rejected = "Rejected";

    public static readonly string[] All = [New, Assigned, InProgress, Resolved, Closed, Rejected];
    public static readonly string[] Open = [New, Assigned, InProgress];
}

public static class ServiceRequestStatus
{
    public const string Requested = "Requested";
    public const string Confirmed = "Confirmed";
    public const string InProgress = "InProgress";
    public const string Completed = "Completed";
    public const string Cancelled = "Cancelled";

    public static readonly string[] All = [Requested, Confirmed, InProgress, Completed, Cancelled];
}

public static class RentalStatus
{
    public const string Pending = "Pending";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public const string Active = "Active";
    public const string Ended = "Ended";

    public static readonly string[] All = [Pending, Approved, Rejected, Active, Ended];
}

public static class VisitorStatus
{
    public const string Registered = "Registered";
    public const string CheckedIn = "CheckedIn";
    public const string CheckedOut = "CheckedOut";
    public const string Cancelled = "Cancelled";
    public const string Expired = "Expired";

    public static readonly string[] All = [Registered, CheckedIn, CheckedOut, Cancelled, Expired];
}

public static class InvoiceStatus
{
    public const string Unpaid = "Unpaid";
    public const string Paid = "Paid";
    public const string Overdue = "Overdue";
    public const string Cancelled = "Cancelled";
    public const string Refunded = "Refunded";

    // Invoices that still need to be paid.
    public static readonly string[] Outstanding = [Unpaid, Overdue];
}

// Payment.Method values (at most 10 characters). Credit, Debit and TNG are mock online payments
// made by residents on the Pay page (AF-14). Offline is recorded by the office for payments at the counter.
public static class PaymentMethod
{
    public const string Credit = "Credit";
    public const string Debit = "Debit";
    public const string TouchNGo = "TNG";
    public const string Offline = "Offline";

    public static readonly string[] Online = [Credit, Debit, TouchNGo];
    public static readonly string[] All = [Credit, Debit, TouchNGo, Offline];

    public static string Name(string method) => method switch
    {
        Credit => "Credit card",
        Debit => "Debit card",
        TouchNGo => "Touch 'n Go eWallet",
        Offline => "Offline (office)",
        _ => method
    };
}

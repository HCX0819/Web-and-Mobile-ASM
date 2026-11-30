using CondoCare.Models;

namespace CondoCare.ViewModels;

public class ResidentHomeVM
{
    public List<Announcement> Announcements { get; set; } = [];
    public List<Booking> UpcomingBookings { get; set; } = [];
    public int OpenComplaints { get; set; }
    public int OutstandingInvoices { get; set; }
    public decimal OutstandingAmount { get; set; }
    public int VisitorsToday { get; set; }
}

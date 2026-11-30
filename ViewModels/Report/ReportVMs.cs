namespace CondoCare.ViewModels.Report;

public class DashboardVM
{
    public int BookingsToday { get; set; }
    public Dictionary<string, int> OpenComplaintsByStatus { get; set; } = [];
    public int PendingServiceRequests { get; set; }
    public int ExpectedVisitorsToday { get; set; }
    public int VisitorsInside { get; set; }
    public int PendingRegistrations { get; set; }
    public int PendingBookingApprovals { get; set; }
    public decimal OverdueAmount { get; set; }
    public int OverdueCount { get; set; }
    public decimal CollectedThisMonth { get; set; }
    public List<Models.Booking> TodayBookings { get; set; } = [];
    public List<Models.Complaint> LatestComplaints { get; set; } = [];
    public List<string> ChartLabels { get; set; } = [];
    public List<decimal> ChartCollected { get; set; } = [];
    public List<int> ChartBookings { get; set; } = [];
}

// A report is a date range, a table and the data for one chart.
public class ReportVM
{
    public string Key { get; set; } = "";
    public string Title { get; set; } = "";
    public DateOnly From { get; set; }
    public DateOnly To { get; set; }
    public string[] Headers { get; set; } = [];
    public List<string[]> Rows { get; set; } = [];
    public string[]? Footer { get; set; }
    public List<string> ChartLabels { get; set; } = [];
    public List<ChartSeries> Series { get; set; } = [];
    public string ChartType { get; set; } = "bar";
    public bool Stacked { get; set; }
    public Dictionary<string, string> Highlights { get; set; } = [];
}

public record ChartSeries(string Label, List<decimal> Data);

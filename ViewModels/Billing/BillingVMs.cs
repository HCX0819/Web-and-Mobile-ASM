using System.ComponentModel.DataAnnotations;
using CondoCare.Validation;

namespace CondoCare.ViewModels.Billing;

// One-off charge for a unit (FR-11.1).
public class InvoiceVM
{
    [Required(ErrorMessage = "Choose a unit.")]
    [Display(Name = "Unit")]
    public int? UnitId { get; set; }

    [Required, RegularExpression("^(Maintenance|Other)$", ErrorMessage = "Choose Maintenance or Other.")]
    public string Type { get; set; } = "Other";

    [Required, Range(0.01, 10000, ErrorMessage = "Amount must be between RM 0.01 and RM 10,000.")]
    [Display(Name = "Amount (RM)")]
    public decimal? Amount { get; set; }

    // Due date must be after the issue date (today).
    [Required, Display(Name = "Due date")]
    public DateOnly? DueDate { get; set; }
}

// Monthly maintenance fees for all units in one batch (FR-11.1).
public class BatchInvoiceVM
{
    [Required, Range(0.01, 10000, ErrorMessage = "Amount must be between RM 0.01 and RM 10,000.")]
    [Display(Name = "Amount per unit (RM)")]
    public decimal? Amount { get; set; }

    [Required, Display(Name = "Due date")]
    public DateOnly? DueDate { get; set; }
}

public class PaymentFilterVM
{
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public string? Method { get; set; }
    public string? Search { get; set; }
}

public class OverdueUnitVM
{
    public string UnitNo { get; set; } = "";
    public string? Owner { get; set; }
    public int Count { get; set; }
    public decimal Total { get; set; }
    public DateOnly OldestDue { get; set; }
    public List<Models.Invoice> Invoices { get; set; } = [];
}

using System.ComponentModel.DataAnnotations;
using CondoCare.Models;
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

// Mock online payment (AF-14): credit card, debit card or Touch 'n Go eWallet.
// The card number, CVV and PIN are only checked by PaymentService, never saved.
public class PayVM
{
    private const string Card = PaymentMethod.Credit + "|" + PaymentMethod.Debit;

    // The fields of each method. Only the fields of the chosen method are checked.
    public static readonly string[] CardFields = [nameof(CardName), nameof(CardNumber), nameof(CardExpiry), nameof(Cvv)];
    public static readonly string[] WalletFields = [nameof(WalletPhone), nameof(WalletPin)];

    [Required(ErrorMessage = "Choose a payment method.")]
    [RegularExpression("^(Credit|Debit|TNG)$", ErrorMessage = "Choose a payment method.")]
    [Display(Name = "Payment method")]
    public string Method { get; set; } = PaymentMethod.Credit;

    [RequiredIf(nameof(Method), Card, ErrorMessage = "Enter the name on the card.")]
    [StringLength(50), RegularExpression(@"^[A-Za-z][A-Za-z .'@/-]*$", ErrorMessage = "Enter the name as printed on the card.")]
    [Display(Name = "Name on card")]
    public string? CardName { get; set; }

    [RequiredIf(nameof(Method), Card, ErrorMessage = "Enter the card number.")]
    [CardNumber]
    [Display(Name = "Card number")]
    public string? CardNumber { get; set; }

    [RequiredIf(nameof(Method), Card, ErrorMessage = "Enter the expiry date.")]
    [CardExpiry]
    [Display(Name = "Expiry date")]
    public string? CardExpiry { get; set; }

    [RequiredIf(nameof(Method), Card, ErrorMessage = "Enter the CVV.")]
    [RegularExpression(@"^\d{3}$", ErrorMessage = "CVV is the 3 digits on the back of the card.")]
    [Display(Name = "CVV")]
    public string? Cvv { get; set; }

    [RequiredIf(nameof(Method), PaymentMethod.TouchNGo, ErrorMessage = "Enter your eWallet mobile number.")]
    [RegularExpression(@"^01\d[- ]?\d{3,4} ?\d{4}$", ErrorMessage = "Enter a valid mobile number, for example 012-3456789.")]
    [Display(Name = "Mobile number")]
    public string? WalletPhone { get; set; }

    [RequiredIf(nameof(Method), PaymentMethod.TouchNGo, ErrorMessage = "Enter your 6-digit PIN.")]
    [RegularExpression(@"^\d{6}$", ErrorMessage = "The PIN must be 6 digits.")]
    [Display(Name = "6-digit PIN")]
    public string? WalletPin { get; set; }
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

using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Models;

// Method: Credit, Debit, TNG (Touch 'n Go eWallet) or Offline. See PaymentMethod in Lists.cs.
[Index(nameof(ReceiptNo), IsUnique = true)]
public class Payment
{
    public int PaymentId { get; set; }

    [Precision(10, 2)]
    public decimal Amount { get; set; }

    [Required, MaxLength(10)]
    public string Method { get; set; } = "";

    public DateTime PaidAt { get; set; }

    [Required, MaxLength(20)]
    public string ReceiptNo { get; set; } = "";

    public int InvoiceId { get; set; }
    public Invoice Invoice { get; set; } = null!;
}

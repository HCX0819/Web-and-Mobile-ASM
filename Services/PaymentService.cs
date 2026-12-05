using CondoCare.Models;

namespace CondoCare.Services;

// AF-14: mock payment gateway for the demo. No real money moves and no outside service is called.
// Card numbers, CVVs and PINs are only checked here: they are never saved or logged.
// Only the method (Credit, Debit or TNG) is stored with the payment.
public class PaymentService
{
    // Demo values, also listed on the Pay page and in README.txt.
    public const string DeclinedCard = "4000000000000002";   // the bank declines the card
    public const string NoFundsCard = "4000000000009995";    // not enough balance or credit limit
    public const string WalletPin = "123456";                // the only PIN the mock eWallet accepts

    // Approved: Message says how it was paid ("Visa credit card ending 1111").
    // Declined: Message gives the reason to show the resident.
    public record Result(bool Approved, string Message);

    public Result ChargeCard(string method, string cardNumber)
    {
        string digits = Digits(cardNumber);
        bool debit = method == PaymentMethod.Debit;
        return digits switch
        {
            DeclinedCard => new(false, "Your card was declined by the bank. Please use another card."),
            NoFundsCard => new(false, debit ? "Insufficient funds in the account linked to this card." : "This payment is over the card's available credit limit."),
            _ => new(true, $"{CardBrand(digits)} {(debit ? "debit" : "credit")} card ending {digits[^4..]}")
        };
    }

    public Result ChargeWallet(string phone, string pin)
    {
        string digits = Digits(phone);
        return pin == WalletPin
            ? new(true, $"Touch 'n Go eWallet ({digits[..3]}-xxx {digits[^4..]})")
            : new(false, "Incorrect eWallet PIN. Please try again.");
    }

    // ---------- Card checks, shared with CardNumberAttribute ----------

    public static string Digits(string? value) => new((value ?? "").Where(char.IsAsciiDigit).ToArray());

    public static string? CardBrand(string digits) =>
        digits.StartsWith('4') ? "Visa"
        : digits.Length >= 2 && (digits[0] == '5' && digits[1] is >= '1' and <= '5' || digits[0] == '2' && digits[1] is >= '2' and <= '7') ? "Mastercard"
        : null;

    // 16-digit Visa or Mastercard number (spaces or dashes allowed) that passes the Luhn check digit test.
    public static bool IsValidCardNumber(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Any(c => !char.IsAsciiDigit(c) && c != ' ' && c != '-')) return false;
        string digits = Digits(value);
        if (digits.Length != 16 || CardBrand(digits) == null) return false;

        int sum = 0;
        for (int i = 0; i < digits.Length; i++)
        {
            int n = digits[^(i + 1)] - '0';
            if (i % 2 == 1) { n *= 2; if (n > 9) n -= 9; }
            sum += n;
        }
        return sum % 10 == 0;
    }
}

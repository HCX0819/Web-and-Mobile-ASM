using CondoCare.Models;
using Stripe;
using Invoice = CondoCare.Models.Invoice;
using Stripe.Checkout;

namespace CondoCare.Services;

// AF-14: Stripe Checkout in test mode. The amount always comes from the invoice on the server.
// When no Stripe key is configured, the controller uses a clearly labelled simulated test checkout instead.
public class PaymentService(IConfiguration config)
{
    public bool IsConfigured => (config["Stripe:SecretKey"] ?? "").StartsWith("sk_test_");

    private RequestOptions Options => new() { ApiKey = config["Stripe:SecretKey"] };

    public async Task<string> CreateCheckoutAsync(Invoice invoice, string successUrl, string cancelUrl)
    {
        var options = new SessionCreateOptions
        {
            Mode = "payment",
            SuccessUrl = successUrl + "?session_id={CHECKOUT_SESSION_ID}",
            CancelUrl = cancelUrl,
            ClientReferenceId = invoice.InvoiceId.ToString(),
            Metadata = new Dictionary<string, string> { ["invoiceId"] = invoice.InvoiceId.ToString() },
            LineItems =
            [
                new SessionLineItemOptions
                {
                    Quantity = 1,
                    PriceData = new SessionLineItemPriceDataOptions
                    {
                        Currency = "myr",
                        UnitAmount = (long)Math.Round(invoice.Amount * 100),
                        ProductData = new SessionLineItemPriceDataProductDataOptions
                        {
                            Name = $"{invoice.InvoiceNo} ({invoice.Type})",
                            Description = InvoiceService.Describe(invoice)
                        }
                    }
                }
            ]
        };
        var session = await new SessionService().CreateAsync(options, Options);
        return session.Url;
    }

    // Returns the invoice ID when the session is paid, otherwise null.
    public async Task<(int InvoiceId, decimal Amount)?> GetPaidSessionAsync(string sessionId)
    {
        var session = await new SessionService().GetAsync(sessionId, null, Options);
        if (session.PaymentStatus != "paid") return null;
        if (!int.TryParse(session.Metadata.GetValueOrDefault("invoiceId"), out int invoiceId)) return null;
        return (invoiceId, (session.AmountTotal ?? 0) / 100m);
    }
}

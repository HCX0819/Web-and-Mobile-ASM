using CondoCare.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace CondoCare.Services;

// PDF documents: invoices and receipts (AF-15), booking e-passes (AF-6) and report exports (AF-16).
public class PdfService
{
    private const string Brand = "#0F766E";

    static PdfService() => QuestPDF.Settings.License = LicenseType.Community;

    private static byte[] Build(string title, Action<ColumnDescriptor> content) =>
        Document.Create(doc => doc.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(36);
            page.DefaultTextStyle(t => t.FontSize(10).FontColor("#1F2937"));

            page.Header().PaddingBottom(16).Row(row =>
            {
                row.RelativeItem().Column(c =>
                {
                    c.Item().Text("CondoCare").FontSize(20).Bold().FontColor(Brand);
                    c.Item().Text("Condominium Management Office").FontSize(9).FontColor("#64748B");
                });
                row.RelativeItem().AlignRight().AlignBottom().Text(title).FontSize(16).SemiBold();
            });

            page.Content().Column(content);

            page.Footer().AlignCenter().Text(t =>
            {
                t.Span("Generated on " + DateTime.Now.ToString("dd MMM yyyy, h:mm tt") + "  |  Page ").FontSize(8).FontColor("#64748B");
                t.CurrentPageNumber().FontSize(8).FontColor("#64748B");
            });
        })).GeneratePdf();

    private static void Field(ColumnDescriptor c, string label, string value) =>
        c.Item().PaddingVertical(2).Row(r =>
        {
            r.ConstantItem(130).Text(label).FontColor("#64748B");
            r.RelativeItem().Text(value).SemiBold();
        });

    public byte[] Invoice(Invoice invoice) => Build("INVOICE", c =>
    {
        Field(c, "Invoice No.", invoice.InvoiceNo);
        Field(c, "Unit", invoice.Unit.UnitNo);
        Field(c, "Bill to", invoice.Payer?.Name ?? "Unit owner");
        Field(c, "Issued", invoice.IssuedAt.ToString("dd MMM yyyy"));
        Field(c, "Due date", invoice.DueDate.ToString("dd MMM yyyy"));
        Field(c, "Status", invoice.Status);

        c.Item().PaddingTop(20).Table(t =>
        {
            t.ColumnsDefinition(cd => { cd.RelativeColumn(3); cd.RelativeColumn(1); });
            t.Header(h =>
            {
                h.Cell().Background(Brand).Padding(6).Text("Description").FontColor(Colors.White).SemiBold();
                h.Cell().Background(Brand).Padding(6).AlignRight().Text("Amount (RM)").FontColor(Colors.White).SemiBold();
            });
            t.Cell().BorderBottom(1).BorderColor("#E2E8F0").Padding(6).Text(InvoiceService.Describe(invoice));
            t.Cell().BorderBottom(1).BorderColor("#E2E8F0").Padding(6).AlignRight().Text(invoice.Amount.ToString("N2"));
            t.Cell().Padding(6).AlignRight().Text("Total").Bold();
            t.Cell().Padding(6).AlignRight().Text(invoice.Amount.ToString("N2")).Bold();
        });

        c.Item().PaddingTop(24).Text("Please pay before the due date through the CondoCare resident portal or at the management office.").FontColor("#64748B");
    });

    public byte[] Receipt(Payment payment) => Build("OFFICIAL RECEIPT", c =>
    {
        Field(c, "Receipt No.", payment.ReceiptNo);
        Field(c, "Invoice No.", payment.Invoice.InvoiceNo);
        Field(c, "Unit", payment.Invoice.Unit.UnitNo);
        Field(c, "Received from", payment.Invoice.Payer?.Name ?? "Unit owner");
        Field(c, "Payment date", payment.PaidAt.ToString("dd MMM yyyy, h:mm tt"));
        Field(c, "Method", PaymentMethod.Name(payment.Method));
        Field(c, "For", InvoiceService.Describe(payment.Invoice));
        c.Item().PaddingTop(16).Background("#F0FDFA").Padding(12).Row(r =>
        {
            r.RelativeItem().Text("Amount received").SemiBold();
            r.RelativeItem().AlignRight().Text("RM " + payment.Amount.ToString("N2")).FontSize(16).Bold().FontColor(Brand);
        });
        c.Item().PaddingTop(24).Text("Thank you for your payment.").FontColor("#64748B");
    });

    public byte[] BookingPass(Booking booking, byte[] qrPng) => Build("BOOKING E-PASS", c =>
    {
        c.Item().AlignCenter().Width(180).Image(qrPng);
        c.Item().PaddingTop(10).AlignCenter().Text("Show this QR code at the facility").FontColor("#64748B");
        c.Item().PaddingTop(20);
        Field(c, "Booking No.", "B" + booking.BookingId.ToString("D5"));
        Field(c, "Facility", booking.Facility.Name);
        Field(c, "Date", booking.Date.ToString("dddd, dd MMM yyyy"));
        Field(c, "Time", $"{booking.StartTime:h:mm tt} - {booking.EndTime:h:mm tt}");
        Field(c, "Booked by", booking.User.Name);
        Field(c, "Unit", booking.User.Unit?.UnitNo ?? "-");
    });

    public byte[] Report(string title, string subtitle, string[] headers, IEnumerable<string[]> rows) => Build(title.ToUpperInvariant(), c =>
    {
        c.Item().PaddingBottom(10).Text(subtitle).FontColor("#64748B");
        c.Item().Table(t =>
        {
            t.ColumnsDefinition(cd => { foreach (var _ in headers) cd.RelativeColumn(); });
            t.Header(h =>
            {
                foreach (var head in headers)
                    h.Cell().Background(Brand).Padding(5).Text(head).FontColor(Colors.White).SemiBold();
            });
            foreach (var row in rows)
                foreach (var cell in row)
                    t.Cell().BorderBottom(1).BorderColor("#E2E8F0").Padding(5).Text(cell);
        });
    });
}

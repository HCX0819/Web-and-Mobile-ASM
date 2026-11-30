using QRCoder;

namespace CondoCare.Services;

// QR code images for visitor passes (Module 10) and booking e-passes (AF-6).
public class QrService
{
    public byte[] GeneratePng(string payload, int pixelsPerModule = 10)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.Q);
        return new PngByteQRCode(data).GetGraphic(pixelsPerModule);
    }

    public string GenerateDataUri(string payload) =>
        "data:image/png;base64," + Convert.ToBase64String(GeneratePng(payload));

    // The booking e-pass payload is built from the booking ID when the pass is created,
    // so it does not need to be stored in the database (AF-6).
    public static string BookingPayload(int bookingId) => $"CONDOCARE-BOOKING-{bookingId}";
}

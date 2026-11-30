using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace CondoCare.Services;

public record EmailAttachment(string FileName, byte[] Content, string ContentType);

// Sends email through SMTP (MailKit) using the "Smtp" section of appsettings.json.
// When no SMTP host is configured, the message is saved as an .eml file in App_Data/Emails instead,
// so the activation and reset links still work during development and demonstration.
public class EmailService(IConfiguration config, IWebHostEnvironment env, ILogger<EmailService> logger)
{
    public async Task SendAsync(string toEmail, string toName, string subject, string htmlBody, params EmailAttachment[] attachments)
    {
        var smtp = config.GetSection("Smtp");
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(smtp["FromName"] ?? "CondoCare", smtp["From"] ?? "no-reply@condocare.test"));
        message.To.Add(new MailboxAddress(toName, toEmail));
        message.Subject = subject;

        var body = new BodyBuilder { HtmlBody = Wrap(subject, htmlBody) };
        foreach (var a in attachments)
            body.Attachments.Add(a.FileName, a.Content, ContentType.Parse(a.ContentType));
        message.Body = body.ToMessageBody();

        try
        {
            if (string.IsNullOrWhiteSpace(smtp["Host"]))
            {
                await SaveToPickupFolderAsync(message);
                return;
            }

            using var client = new SmtpClient();
            await client.ConnectAsync(smtp["Host"]!, smtp.GetValue("Port", 587), SecureSocketOptions.StartTls);
            if (!string.IsNullOrWhiteSpace(smtp["User"]))
                await client.AuthenticateAsync(smtp["User"]!, smtp["Password"] ?? "");
            await client.SendAsync(new SendRequest(message));
            await client.DisconnectAsync(true);
        }
        catch (Exception ex)
        {
            // Email failure must not break the user's action; keep a copy so nothing is lost.
            logger.LogError(ex, "Sending email to {Email} failed, saving to pickup folder", toEmail);
            await SaveToPickupFolderAsync(message);
        }
    }

    private async Task SaveToPickupFolderAsync(MimeMessage message)
    {
        string folder = Path.Combine(env.ContentRootPath, "App_Data", "Emails");
        Directory.CreateDirectory(folder);
        string file = Path.Combine(folder, $"{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.eml");
        await message.WriteToAsync(file);
        logger.LogInformation("Email \"{Subject}\" to {To} saved to {File}", message.Subject, message.To, file);
    }

    private static string Wrap(string title, string content) => $"""
        <div style="font-family:Segoe UI,Arial,sans-serif;max-width:560px;margin:auto;border:1px solid #e3e8ee;border-radius:8px;overflow:hidden">
          <div style="background:#0f766e;color:#fff;padding:16px 24px;font-size:18px;font-weight:600">CondoCare</div>
          <div style="padding:24px;color:#1f2937;font-size:14px;line-height:1.6">
            <h2 style="margin-top:0;font-size:18px">{System.Net.WebUtility.HtmlEncode(title)}</h2>
            {content}
          </div>
          <div style="padding:12px 24px;background:#f8fafc;color:#64748b;font-size:12px">This is an automated message from the CondoCare management office.</div>
        </div>
        """;

    public static string Button(string url, string text) =>
        $"""<p><a href="{url}" style="display:inline-block;background:#0f766e;color:#fff;padding:10px 18px;border-radius:6px;text-decoration:none">{text}</a></p><p style="font-size:12px;color:#64748b">Or copy this link: {url}</p>""";
}

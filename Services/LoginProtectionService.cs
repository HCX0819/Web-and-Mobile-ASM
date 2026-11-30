using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;

namespace CondoCare.Services;

// AF-1: counts failed logins per email in server memory (no database column, BR-02).
// After 3 consecutive failures the account is blocked for 15 minutes.
// The count resets on a successful login, when the block ends, or when the application restarts.
public class LoginProtectionService(IMemoryCache cache)
{
    public const int MaxAttempts = 3;
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    private class Entry
    {
        public int Failures;
        public DateTime? LockedUntil;
    }

    private static string Key(string email) => "login:" + email.Trim().ToLowerInvariant();

    private Entry Get(string email) => cache.GetOrCreate(Key(email), e =>
    {
        e.SlidingExpiration = TimeSpan.FromHours(1);
        return new Entry();
    })!;

    // Remaining lockout time, or null when the account is not locked.
    public TimeSpan? GetLockout(string email)
    {
        var entry = Get(email);
        if (entry.LockedUntil is DateTime until)
        {
            if (until > DateTime.Now) return until - DateTime.Now;
            entry.LockedUntil = null;
            entry.Failures = 0;
        }
        return null;
    }

    public int GetFailures(string email) => Get(email).Failures;

    // Records a failed attempt and returns true when the account has just been locked.
    public bool RecordFailure(string email)
    {
        var entry = Get(email);
        entry.Failures++;
        if (entry.Failures >= MaxAttempts)
        {
            entry.LockedUntil = DateTime.Now.Add(LockoutDuration);
            return true;
        }
        return false;
    }

    public void Reset(string email) => cache.Remove(Key(email));
}

// AF-1: Google reCAPTCHA v2 server-side verification. Shown after the first failed attempt.
public class RecaptchaService(IConfiguration config, IHttpClientFactory httpFactory, ILogger<RecaptchaService> logger)
{
    public string? SiteKey => config["Recaptcha:SiteKey"];
    public bool Enabled => !string.IsNullOrWhiteSpace(config["Recaptcha:SecretKey"]);

    public async Task<bool> VerifyAsync(string? token, string? remoteIp)
    {
        if (!Enabled) return true;
        if (string.IsNullOrWhiteSpace(token)) return false;

        try
        {
            var client = httpFactory.CreateClient();
            var response = await client.PostAsync("https://www.google.com/recaptcha/api/siteverify",
                new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["secret"] = config["Recaptcha:SecretKey"]!,
                    ["response"] = token,
                    ["remoteip"] = remoteIp ?? ""
                }));
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            return json.RootElement.GetProperty("success").GetBoolean();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "reCAPTCHA verification failed");
            return false;
        }
    }
}

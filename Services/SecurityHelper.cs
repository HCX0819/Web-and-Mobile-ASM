using System.Security.Claims;
using System.Security.Cryptography;

namespace CondoCare.Services;

// Password hashing (PBKDF2 with a random salt) and random tokens.
// Stored format: "{iterations}.{saltBase64}.{hashBase64}"
public static class SecurityHelper
{
    private const int SaltSize = 16;
    private const int HashSize = 32;
    private const int Iterations = 100_000;

    public static string HashPassword(string password)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, HashSize);
        return $"{Iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
    }

    public static bool VerifyPassword(string password, string storedHash)
    {
        string[] parts = storedHash.Split('.');
        if (parts.Length != 3 || !int.TryParse(parts[0], out int iterations)) return false;

        byte[] salt = Convert.FromBase64String(parts[1]);
        byte[] expected = Convert.FromBase64String(parts[2]);
        byte[] actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }

    // URL-safe random token for activation and password reset links (BR-03).
    public static string NewToken() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    // Unit registration code, for example "A0101-K7Q2". Avoids look-alike characters.
    public static string NewRegistrationCode(string block, int floor, string unitNo)
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        string suffix = new([.. Enumerable.Range(0, 4).Select(_ => chars[RandomNumberGenerator.GetInt32(chars.Length)])]);
        string digits = new([.. unitNo.Where(char.IsLetterOrDigit)]);
        return $"{digits}-{suffix}".ToUpperInvariant();
    }
}

// Helpers to read the logged-in user's claims.
public static class ClaimsExtensions
{
    public const string UnitIdClaim = "UnitId";
    public const string ResidentTypeClaim = "ResidentType";

    public static int GetUserId(this ClaimsPrincipal user) =>
        int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier) ?? "0");

    public static int? GetUnitId(this ClaimsPrincipal user) =>
        int.TryParse(user.FindFirstValue(UnitIdClaim), out int id) ? id : null;

    public static string? GetRole(this ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.Role);

    public static bool IsOwner(this ClaimsPrincipal user) => user.FindFirstValue(ResidentTypeClaim) == "Owner";
}

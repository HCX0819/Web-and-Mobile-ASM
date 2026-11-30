namespace CondoCare.Services;

// Safe photo upload (BR-10): checks extension, content type, size and the file signature,
// then saves the file under wwwroot/uploads/{folder} with a generated name.
public class UploadService(IWebHostEnvironment env)
{
    public const long MaxBytes = 2 * 1024 * 1024;
    private static readonly string[] Extensions = [".jpg", ".jpeg", ".png"];
    private static readonly string[] ContentTypes = ["image/jpeg", "image/png"];

    // Returns an error message, or null when the file is acceptable.
    public static string? Validate(IFormFile? file)
    {
        if (file == null) return null;
        if (file.Length == 0) return "The photo is empty.";
        if (file.Length > MaxBytes) return "The photo must be 2 MB or smaller.";

        string ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!Extensions.Contains(ext) || !ContentTypes.Contains(file.ContentType.ToLowerInvariant()))
            return "The photo must be a JPG or PNG image.";

        // Check the magic number so a renamed file is rejected.
        Span<byte> header = stackalloc byte[8];
        using var stream = file.OpenReadStream();
        int read = stream.Read(header);
        bool isJpg = read >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;
        bool isPng = read >= 8 && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47;
        return isJpg || isPng ? null : "The file content is not a valid JPG or PNG image.";
    }

    public async Task<string> SaveAsync(IFormFile file, string folder)
    {
        string ext = Path.GetExtension(file.FileName).ToLowerInvariant() == ".png" ? ".png" : ".jpg";
        string fileName = Guid.NewGuid().ToString("N") + ext;
        string dir = Path.Combine(env.WebRootPath, "uploads", folder);
        Directory.CreateDirectory(dir);
        await using var output = File.Create(Path.Combine(dir, fileName));
        await file.CopyToAsync(output);
        return fileName;
    }

    public void Delete(string? fileName, string folder)
    {
        if (string.IsNullOrEmpty(fileName)) return;
        string path = Path.Combine(env.WebRootPath, "uploads", folder, Path.GetFileName(fileName));
        if (File.Exists(path)) File.Delete(path);
    }
}

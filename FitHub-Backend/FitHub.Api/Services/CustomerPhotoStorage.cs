namespace FitHub.Api.Services;

public static class CustomerPhotoStorage
{
    public const long MaxFileBytes = 5 * 1024 * 1024; // 5 MB
    public const long MaxRequestBodyBytes = 6 * 1024 * 1024; // 6 MB multipart overhead

    private static readonly Dictionary<string, string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["image/jpeg"] = ".jpg",
        ["image/png"] = ".png",
        ["image/webp"] = ".webp"
    };

    public static string GetStorageRoot(IWebHostEnvironment env, IConfiguration configuration)
    {
        var configured = configuration["Storage:CustomerPhotosPath"];
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return Path.IsPathRooted(configured)
                ? configured
                : Path.Combine(env.ContentRootPath, configured);
        }

        return Path.Combine(env.ContentRootPath, "App_Data", "customer-photos");
    }

    public static async Task<(string? FileName, string? Error)> SaveAsync(
        IWebHostEnvironment env,
        IConfiguration configuration,
        IFormFile? file,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            return (null, "Please choose an image file.");
        }

        if (file.Length > MaxFileBytes)
        {
            return (null, "Photo must be 5 MB or smaller.");
        }

        if (!AllowedExtensions.TryGetValue(file.ContentType ?? string.Empty, out var ext))
        {
            return (null, "Only JPG, PNG, and WebP images are allowed.");
        }

        var root = GetStorageRoot(env, configuration);
        Directory.CreateDirectory(root);

        var fileName = $"{Guid.NewGuid():N}{ext}";
        var fullPath = Path.Combine(root, fileName);

        await using var stream = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await file.CopyToAsync(stream, cancellationToken);

        return (fileName, null);
    }

    public static string? ResolvePath(IWebHostEnvironment env, IConfiguration configuration, string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return null;
        }

        var safeName = Path.GetFileName(fileName);
        var root = GetStorageRoot(env, configuration);
        var fullPath = Path.Combine(root, safeName);
        return File.Exists(fullPath) ? fullPath : null;
    }

    public static void DeleteIfExists(IWebHostEnvironment env, IConfiguration configuration, string? fileName)
    {
        var path = ResolvePath(env, configuration, fileName);
        if (path is not null)
        {
            try
            {
                File.Delete(path);
            }
            catch
            {
                // Best-effort cleanup of old photo file.
            }
        }
    }

    public static string GetContentType(string path)
    {
        return Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => "image/jpeg"
        };
    }
}

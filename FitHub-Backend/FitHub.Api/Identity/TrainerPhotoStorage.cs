namespace FitHub.Api.Identity;

public static class TrainerPhotoStorage
{
    public const long MaxPhotoBytes = 5L * 1024 * 1024;
    public const long MaxRequestBodyBytes = 6L * 1024 * 1024;

    public const string KindProfile = "profile";
    public const string KindFitness = "fitness";
    public const string StatusPending = "Pending";
    public const string StatusRejected = "Rejected";

    private static string StorageRoot(IWebHostEnvironment env)
    {
        var root = Path.Combine(env.ContentRootPath, "App_Data", "trainer-photos");
        Directory.CreateDirectory(root);
        return root;
    }

    public static bool IsValidKind(string? kind, out string normalized)
    {
        normalized = kind?.Trim().ToLowerInvariant() ?? string.Empty;
        return normalized is KindProfile or KindFitness;
    }

    public static string? DetectImageExtensionAndContentType(ReadOnlySpan<byte> header, out string contentType)
    {
        contentType = string.Empty;

        // JPEG: FF D8 FF
        if (header.Length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF)
        {
            contentType = "image/jpeg";
            return ".jpg";
        }

        // PNG: 89 50 4E 47 0D 0A 1A 0A
        if (header.Length >= 8 &&
            header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47 &&
            header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A)
        {
            contentType = "image/png";
            return ".png";
        }

        // WebP: RIFF....WEBP
        if (header.Length >= 12 &&
            header[0] == (byte)'R' && header[1] == (byte)'I' && header[2] == (byte)'F' && header[3] == (byte)'F' &&
            header[8] == (byte)'W' && header[9] == (byte)'E' && header[10] == (byte)'B' && header[11] == (byte)'P')
        {
            contentType = "image/webp";
            return ".webp";
        }

        return null;
    }

    public static string ContentTypeFromFileName(string fileName)
    {
        return Path.GetExtension(fileName).ToLowerInvariant() switch
        {
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => "image/jpeg"
        };
    }

    public static async Task<(string? FileName, string? Error)> SaveAsync(
        IWebHostEnvironment env,
        IFormFile file,
        CancellationToken cancellationToken)
    {
        if (file.Length <= 0)
        {
            return (null, "Please select an image file.");
        }

        if (file.Length > MaxPhotoBytes)
        {
            return (null, "Photo must be 5 MB or smaller.");
        }

        await using var source = file.OpenReadStream();
        var header = new byte[12];
        var read = await source.ReadAsync(header.AsMemory(0, header.Length), cancellationToken);
        var ext = DetectImageExtensionAndContentType(header.AsSpan(0, read), out _);
        if (ext is null)
        {
            return (null, "Only valid JPG, PNG, or WebP images are allowed.");
        }

        var fileName = $"{Guid.NewGuid():N}{ext}";
        var fullPath = Path.Combine(StorageRoot(env), fileName);

        await using var destination = File.Create(fullPath);
        await destination.WriteAsync(header.AsMemory(0, read), cancellationToken);
        await source.CopyToAsync(destination, cancellationToken);

        return (fileName, null);
    }

    public static string? ResolveFullPath(IWebHostEnvironment env, string? storedFileName)
    {
        if (string.IsNullOrWhiteSpace(storedFileName))
        {
            return null;
        }

        var safeName = Path.GetFileName(storedFileName);
        if (!string.Equals(safeName, storedFileName, StringComparison.Ordinal))
        {
            return null;
        }

        var fullPath = Path.Combine(StorageRoot(env), safeName);
        return File.Exists(fullPath) ? fullPath : null;
    }

    public static void DeleteIfExists(IWebHostEnvironment env, string? storedFileName)
    {
        var fullPath = ResolveFullPath(env, storedFileName);
        if (fullPath is not null)
        {
            try
            {
                File.Delete(fullPath);
            }
            catch (IOException)
            {
                // Best-effort cleanup.
            }
        }
    }

    public static string BuildPublicUrl(int trainerId, string kind, long versionTicks) =>
        $"/api/trainers/{trainerId}/photo/{kind}?v={versionTicks}";
}

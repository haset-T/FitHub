using FitHub.Application.Machines;
using Microsoft.Extensions.Logging;

namespace FitHub.Infrastructure.Machines;

public class MachineImageOptions
{
    public required string StoragePath { get; init; }
}

public class MachineImageStorage : IMachineImageStorage
{
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] RiffSignature = "RIFF"u8.ToArray();
    private static readonly byte[] WebpSignature = "WEBP"u8.ToArray();

    private readonly string _storageRoot;
    private readonly ILogger<MachineImageStorage> _logger;

    public MachineImageStorage(
        MachineImageOptions options,
        ILogger<MachineImageStorage> logger)
    {
        _logger = logger;
        _storageRoot = options.StoragePath;
        Directory.CreateDirectory(_storageRoot);
    }

    public async Task<ImageSaveResult> SaveImageAsync(
        Stream stream,
        string originalFileName,
        string contentType,
        long maxBytes,
        CancellationToken cancellationToken)
    {
        var ext = Path.GetExtension(originalFileName).ToLowerInvariant();
        var normalizedType = contentType.Trim().ToLowerInvariant();

        if (ext is not (".jpg" or ".jpeg" or ".png" or ".webp"))
        {
            return new(ImageSaveStatus.InvalidType, ErrorMessage: "Only jpg, png, or webp images are allowed.");
        }

        if (normalizedType is not ("image/jpeg" or "image/png" or "image/webp"))
        {
            return new(ImageSaveStatus.InvalidType, ErrorMessage: "Invalid content type. Only jpg, png, or webp images are allowed.");
        }

        var storedExtension = ext == ".jpeg" ? ".jpg" : ext;
        var storedFileName = $"{Guid.NewGuid():N}{storedExtension}";
        var fullPath = GetFullPath(storedFileName);

        long totalBytes = 0;
        var header = new byte[12];
        var headerBytesRead = 0;
        string? verifiedContentType = null;

        try
        {
            await using var fileStream = new FileStream(
                fullPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 81920,
                useAsync: true);

            var buffer = new byte[81920];
            int read;
            while ((read = await stream.ReadAsync(buffer, cancellationToken)) > 0)
            {
                if (headerBytesRead < 12)
                {
                    var needed = Math.Min(12 - headerBytesRead, read);
                    Array.Copy(buffer, 0, header, headerBytesRead, needed);
                    headerBytesRead += needed;

                    if (headerBytesRead == 12)
                    {
                        verifiedContentType = DetectAndVerifySignature(header, ext, normalizedType);
                        if (verifiedContentType is null)
                        {
                            await fileStream.DisposeAsync();
                            TryDelete(storedFileName);
                            return new(ImageSaveStatus.InvalidType, ErrorMessage: "The uploaded file is not a valid jpg, png, or webp image.");
                        }
                    }
                }

                totalBytes += read;
                if (totalBytes > maxBytes)
                {
                    await fileStream.DisposeAsync();
                    TryDelete(storedFileName);
                    return new(ImageSaveStatus.TooLarge, ErrorMessage: "Image file must be 3 MB or smaller.");
                }

                await fileStream.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
            }

            if (headerBytesRead < 12 || verifiedContentType is null)
            {
                await fileStream.DisposeAsync();
                TryDelete(storedFileName);
                return new(ImageSaveStatus.InvalidType, ErrorMessage: "The uploaded file is not a valid jpg, png, or webp image.");
            }
        }
        catch
        {
            TryDelete(storedFileName);
            throw;
        }

        return new(
            ImageSaveStatus.Saved,
            storedFileName,
            verifiedContentType,
            totalBytes);
    }

    public void TryDelete(string storedFileName)
    {
        if (string.IsNullOrWhiteSpace(storedFileName))
        {
            return;
        }

        try
        {
            var fullPath = GetFullPath(storedFileName);
            if (File.Exists(fullPath))
            {
                File.Delete(fullPath);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to delete machine image file {FileName}.", storedFileName);
        }
    }

    public string GetFullPath(string storedFileName) =>
        Path.Combine(_storageRoot, Path.GetFileName(storedFileName));

    public bool Exists(string storedFileName) =>
        !string.IsNullOrWhiteSpace(storedFileName) && File.Exists(GetFullPath(storedFileName));

    private static string? DetectAndVerifySignature(ReadOnlySpan<byte> header, string ext, string contentType)
    {
        var isJpeg = header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;
        if (isJpeg && ext is ".jpg" or ".jpeg" && contentType == "image/jpeg")
        {
            return "image/jpeg";
        }

        var isPng = header[..8].SequenceEqual(PngSignature);
        if (isPng && ext == ".png" && contentType == "image/png")
        {
            return "image/png";
        }

        var isWebp = header[..4].SequenceEqual(RiffSignature) && header.Slice(8, 4).SequenceEqual(WebpSignature);
        if (isWebp && ext == ".webp" && contentType == "image/webp")
        {
            return "image/webp";
        }

        return null;
    }
}

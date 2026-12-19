using FitHub.Application.Machines;
using Microsoft.Extensions.Logging;

namespace FitHub.Infrastructure.Machines;

public class MachineVideoOptions
{
    public required string StoragePath { get; init; }
}

public class MachineVideoStorage : IMachineVideoStorage
{
    private static readonly byte[] FtypSignature = "ftyp"u8.ToArray();
    private readonly string _storageRoot;
    private readonly ILogger<MachineVideoStorage> _logger;

    public MachineVideoStorage(
        MachineVideoOptions options,
        ILogger<MachineVideoStorage> logger)
    {
        _logger = logger;
        _storageRoot = options.StoragePath;
        Directory.CreateDirectory(_storageRoot);
    }

    public async Task<VideoSaveResult> SaveMp4Async(
        Stream stream,
        string originalFileName,
        string contentType,
        long maxBytes,
        CancellationToken cancellationToken)
    {
        var ext = Path.GetExtension(originalFileName);
        if (!string.Equals(ext, ".mp4", StringComparison.OrdinalIgnoreCase))
        {
            return new(VideoSaveStatus.InvalidType, ErrorMessage: "Only .mp4 video files are allowed.");
        }

        if (!string.Equals(contentType, "video/mp4", StringComparison.OrdinalIgnoreCase))
        {
            return new(VideoSaveStatus.InvalidType, ErrorMessage: "Invalid content type. Only video/mp4 is allowed.");
        }

        var storedFileName = $"{Guid.NewGuid():N}.mp4";
        var fullPath = GetFullPath(storedFileName);
        long totalBytes = 0;
        var header = new byte[8];
        var headerBytesRead = 0;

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
                if (headerBytesRead < 8)
                {
                    var needed = Math.Min(8 - headerBytesRead, read);
                    Array.Copy(buffer, 0, header, headerBytesRead, needed);
                    headerBytesRead += needed;

                    if (headerBytesRead == 8 &&
                        !header.AsSpan(4, 4).SequenceEqual(FtypSignature))
                    {
                        await fileStream.DisposeAsync();
                        TryDelete(storedFileName);
                        return new(VideoSaveStatus.InvalidType, ErrorMessage: "The uploaded file is not a valid MP4 video.");
                    }
                }

                totalBytes += read;
                if (totalBytes > maxBytes)
                {
                    await fileStream.DisposeAsync();
                    TryDelete(storedFileName);
                    return new(VideoSaveStatus.TooLarge, ErrorMessage: "Video file must be 30 MB or smaller.");
                }

                await fileStream.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
            }

            if (headerBytesRead < 8 || !header.AsSpan(4, 4).SequenceEqual(FtypSignature))
            {
                await fileStream.DisposeAsync();
                TryDelete(storedFileName);
                return new(VideoSaveStatus.InvalidType, ErrorMessage: "The uploaded file is not a valid MP4 video.");
            }
        }
        catch
        {
            TryDelete(storedFileName);
            throw;
        }

        return new(
            VideoSaveStatus.Saved,
            storedFileName,
            "video/mp4",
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
            _logger.LogWarning(ex, "Failed to delete machine video file {FileName}.", storedFileName);
        }
    }

    public string GetFullPath(string storedFileName) =>
        Path.Combine(_storageRoot, Path.GetFileName(storedFileName));

    public bool Exists(string storedFileName) =>
        !string.IsNullOrWhiteSpace(storedFileName) && File.Exists(GetFullPath(storedFileName));
}

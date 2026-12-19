namespace FitHub.Application.Machines;

public enum VideoSaveStatus
{
    Saved,
    InvalidType,
    TooLarge
}

public record VideoSaveResult(
    VideoSaveStatus Status,
    string? StoredFileName = null,
    string? ContentType = null,
    long SizeBytes = 0,
    string? ErrorMessage = null);

public interface IMachineVideoStorage
{
    Task<VideoSaveResult> SaveMp4Async(
        Stream stream,
        string originalFileName,
        string contentType,
        long maxBytes,
        CancellationToken cancellationToken);

    void TryDelete(string storedFileName);

    string GetFullPath(string storedFileName);
    bool Exists(string storedFileName);
}

namespace FitHub.Application.Machines;

public enum ImageSaveStatus
{
    Saved,
    InvalidType,
    TooLarge
}

public record ImageSaveResult(
    ImageSaveStatus Status,
    string? StoredFileName = null,
    string? ContentType = null,
    long SizeBytes = 0,
    string? ErrorMessage = null);

public interface IMachineImageStorage
{
    Task<ImageSaveResult> SaveImageAsync(
        Stream stream,
        string originalFileName,
        string contentType,
        long maxBytes,
        CancellationToken cancellationToken);

    void TryDelete(string storedFileName);
    string GetFullPath(string storedFileName);
    bool Exists(string storedFileName);
}

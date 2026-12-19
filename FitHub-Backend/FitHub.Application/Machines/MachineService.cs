using System.Text.RegularExpressions;
using FitHub.Domain.Entities;

namespace FitHub.Application.Machines;

public partial class MachineService(
    IMachineRepository repository,
    IMachineVideoStorage videoStorage,
    IMachineImageStorage imageStorage)
{
    public const long MaxVideoBytes = 30L * 1024 * 1024;
    public const long MaxImageBytes = 3L * 1024 * 1024;

    private static readonly HashSet<string> AllowedYouTubeHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "youtube.com",
        "www.youtube.com",
        "m.youtube.com",
        "youtu.be"
    };

    [GeneratedRegex(@"^[A-Za-z0-9_-]{11}$")]
    private static partial Regex YouTubeIdRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex MultiSpaceRegex();

    public async Task<List<MachineDto>> GetActiveAsync(CancellationToken cancellationToken)
    {
        var machines = await repository.GetActiveAsync(cancellationToken);
        return machines.Select(ToDto).ToList();
    }

    public async Task<MachineDto?> GetActiveByIdAsync(int id, CancellationToken cancellationToken)
    {
        var machine = await repository.GetActiveByIdAsync(id, cancellationToken);
        return machine is null ? null : ToDto(machine);
    }

    public async Task<List<AdminMachineDto>> GetAllAsync(CancellationToken cancellationToken)
    {
        var machines = await repository.GetAllAsync(cancellationToken);
        return machines.Select(ToAdminDto).ToList();
    }

    public async Task<MachineActionResult<AdminMachineDto>> CreateAsync(
        SaveMachineRequest request,
        CancellationToken cancellationToken)
    {
        var name = NormalizeDisplayName(request.Name);
        if (string.IsNullOrEmpty(name))
        {
            return new(MachineActionStatus.InvalidInput, ErrorMessage: "Machine name is required.");
        }

        var youtubeUrl = string.IsNullOrWhiteSpace(request.YouTubeUrl) ? null : request.YouTubeUrl.Trim();
        if (youtubeUrl is not null && !IsValidYouTubeUrl(youtubeUrl))
        {
            return new(MachineActionStatus.InvalidInput, ErrorMessage: "Please enter a valid YouTube link (youtube.com/watch?v=..., youtu.be/..., or youtube.com/embed/...).");
        }

        var normalized = NormalizeKey(name);
        if (await repository.NormalizedNameExistsAsync(normalized, null, cancellationToken))
        {
            return new(MachineActionStatus.NameTaken, ErrorMessage: $"A machine named '{name}' already exists.");
        }

        var now = DateTime.UtcNow;
        var machine = new Machine
        {
            Name = name,
            NormalizedName = normalized,
            MuscleGroup = request.MuscleGroup!.Value,
            ShortDescription = request.ShortDescription.Trim(),
            HowToUseSteps = request.HowToUseSteps.Trim(),
            YouTubeUrl = youtubeUrl,
            IsActive = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        if (!await repository.AddAsync(machine, cancellationToken))
        {
            return new(MachineActionStatus.NameTaken, ErrorMessage: $"A machine named '{name}' already exists.");
        }

        return new(MachineActionStatus.Success, ToAdminDto(machine));
    }

    public async Task<MachineActionResult<AdminMachineDto>> UpdateAsync(
        int id,
        SaveMachineRequest request,
        CancellationToken cancellationToken)
    {
        var machine = await repository.GetByIdAsync(id, cancellationToken);
        if (machine is null)
        {
            return new(MachineActionStatus.NotFound, ErrorMessage: "Machine not found.");
        }

        var name = NormalizeDisplayName(request.Name);
        if (string.IsNullOrEmpty(name))
        {
            return new(MachineActionStatus.InvalidInput, ErrorMessage: "Machine name is required.");
        }

        var youtubeUrl = string.IsNullOrWhiteSpace(request.YouTubeUrl) ? null : request.YouTubeUrl.Trim();
        if (youtubeUrl is not null && !IsValidYouTubeUrl(youtubeUrl))
        {
            return new(MachineActionStatus.InvalidInput, ErrorMessage: "Please enter a valid YouTube link (youtube.com/watch?v=..., youtu.be/..., or youtube.com/embed/...).");
        }

        var normalized = NormalizeKey(name);
        if (await repository.NormalizedNameExistsAsync(normalized, id, cancellationToken))
        {
            return new(MachineActionStatus.NameTaken, ErrorMessage: $"A machine named '{name}' already exists.");
        }

        machine.Name = name;
        machine.NormalizedName = normalized;
        machine.MuscleGroup = request.MuscleGroup!.Value;
        machine.ShortDescription = request.ShortDescription.Trim();
        machine.HowToUseSteps = request.HowToUseSteps.Trim();
        machine.YouTubeUrl = youtubeUrl;
        machine.UpdatedAtUtc = DateTime.UtcNow;

        if (!await repository.SaveAsync(cancellationToken))
        {
            return new(MachineActionStatus.NameTaken, ErrorMessage: $"A machine named '{name}' already exists.");
        }

        return new(MachineActionStatus.Success, ToAdminDto(machine));
    }

    public async Task<MachineActionResult<AdminMachineDto>> SetActiveAsync(
        int id,
        bool isActive,
        CancellationToken cancellationToken)
    {
        var machine = await repository.GetByIdAsync(id, cancellationToken);
        if (machine is null)
        {
            return new(MachineActionStatus.NotFound, ErrorMessage: "Machine not found.");
        }

        machine.IsActive = isActive;
        machine.UpdatedAtUtc = DateTime.UtcNow;
        await repository.SaveAsync(cancellationToken);

        return new(MachineActionStatus.Success, ToAdminDto(machine));
    }

    public async Task<MachineActionResult<AdminMachineDto>> UploadVideoAsync(
        int id,
        Stream stream,
        string originalFileName,
        string contentType,
        CancellationToken cancellationToken)
    {
        var machine = await repository.GetByIdAsync(id, cancellationToken);
        if (machine is null)
        {
            return new(MachineActionStatus.NotFound, ErrorMessage: "Machine not found.");
        }

        var saveResult = await videoStorage.SaveMp4Async(
            stream, originalFileName, contentType, MaxVideoBytes, cancellationToken);

        if (saveResult.Status == VideoSaveStatus.TooLarge)
        {
            return new(MachineActionStatus.PayloadTooLarge, ErrorMessage: saveResult.ErrorMessage);
        }

        if (saveResult.Status != VideoSaveStatus.Saved)
        {
            return new(MachineActionStatus.InvalidInput, ErrorMessage: saveResult.ErrorMessage);
        }

        var oldVideoFileName = machine.VideoFileName;

        machine.VideoFileName = saveResult.StoredFileName;
        machine.VideoContentType = saveResult.ContentType;
        machine.VideoSizeBytes = saveResult.SizeBytes;
        machine.UpdatedAtUtc = DateTime.UtcNow;

        bool saved;
        try
        {
            saved = await repository.SaveAsync(cancellationToken);
        }
        catch
        {
            videoStorage.TryDelete(saveResult.StoredFileName!);
            throw;
        }

        if (!saved)
        {
            videoStorage.TryDelete(saveResult.StoredFileName!);
            return new(MachineActionStatus.InvalidInput, ErrorMessage: "Could not save video metadata.");
        }

        if (oldVideoFileName is not null)
        {
            videoStorage.TryDelete(oldVideoFileName);
        }

        return new(MachineActionStatus.Success, ToAdminDto(machine));
    }

    public async Task<MachineActionResult<AdminMachineDto>> RemoveVideoAsync(
        int id,
        CancellationToken cancellationToken)
    {
        var machine = await repository.GetByIdAsync(id, cancellationToken);
        if (machine is null)
        {
            return new(MachineActionStatus.NotFound, ErrorMessage: "Machine not found.");
        }

        var oldVideoFileName = machine.VideoFileName;
        machine.VideoFileName = null;
        machine.VideoContentType = null;
        machine.VideoSizeBytes = null;
        machine.UpdatedAtUtc = DateTime.UtcNow;

        await repository.SaveAsync(cancellationToken);

        if (oldVideoFileName is not null)
        {
            videoStorage.TryDelete(oldVideoFileName);
        }

        return new(MachineActionStatus.Success, ToAdminDto(machine));
    }

    public async Task<VideoStreamInfo?> GetVideoStreamInfoAsync(
        int id,
        bool activeOnly,
        CancellationToken cancellationToken)
    {
        var machine = activeOnly
            ? await repository.GetActiveByIdAsync(id, cancellationToken)
            : await repository.GetByIdAsync(id, cancellationToken);

        if (machine is null || string.IsNullOrWhiteSpace(machine.VideoFileName))
        {
            return null;
        }

        if (!videoStorage.Exists(machine.VideoFileName))
        {
            return null;
        }

        return new VideoStreamInfo(
            videoStorage.GetFullPath(machine.VideoFileName),
            machine.VideoContentType ?? "video/mp4");
    }

    public async Task<MachineActionResult<AdminMachineDto>> UploadImageAsync(
        int id,
        Stream stream,
        string originalFileName,
        string contentType,
        CancellationToken cancellationToken)
    {
        var machine = await repository.GetByIdAsync(id, cancellationToken);
        if (machine is null)
        {
            return new(MachineActionStatus.NotFound, ErrorMessage: "Machine not found.");
        }

        var saveResult = await imageStorage.SaveImageAsync(
            stream, originalFileName, contentType, MaxImageBytes, cancellationToken);

        if (saveResult.Status == ImageSaveStatus.TooLarge)
        {
            return new(MachineActionStatus.PayloadTooLarge, ErrorMessage: saveResult.ErrorMessage);
        }

        if (saveResult.Status != ImageSaveStatus.Saved)
        {
            return new(MachineActionStatus.InvalidInput, ErrorMessage: saveResult.ErrorMessage);
        }

        var oldImageFileName = machine.ImageFileName;

        machine.ImageFileName = saveResult.StoredFileName;
        machine.ImageContentType = saveResult.ContentType;
        machine.ImageSizeBytes = saveResult.SizeBytes;
        machine.UpdatedAtUtc = DateTime.UtcNow;

        bool saved;
        try
        {
            saved = await repository.SaveAsync(cancellationToken);
        }
        catch
        {
            imageStorage.TryDelete(saveResult.StoredFileName!);
            throw;
        }

        if (!saved)
        {
            imageStorage.TryDelete(saveResult.StoredFileName!);
            return new(MachineActionStatus.InvalidInput, ErrorMessage: "Could not save image metadata.");
        }

        if (oldImageFileName is not null)
        {
            imageStorage.TryDelete(oldImageFileName);
        }

        return new(MachineActionStatus.Success, ToAdminDto(machine));
    }

    public async Task<MachineActionResult<AdminMachineDto>> RemoveImageAsync(
        int id,
        CancellationToken cancellationToken)
    {
        var machine = await repository.GetByIdAsync(id, cancellationToken);
        if (machine is null)
        {
            return new(MachineActionStatus.NotFound, ErrorMessage: "Machine not found.");
        }

        var oldImageFileName = machine.ImageFileName;
        machine.ImageFileName = null;
        machine.ImageContentType = null;
        machine.ImageSizeBytes = null;
        machine.UpdatedAtUtc = DateTime.UtcNow;

        await repository.SaveAsync(cancellationToken);

        if (oldImageFileName is not null)
        {
            imageStorage.TryDelete(oldImageFileName);
        }

        return new(MachineActionStatus.Success, ToAdminDto(machine));
    }

    public async Task<ImageStreamInfo?> GetImageStreamInfoAsync(
        int id,
        bool activeOnly,
        CancellationToken cancellationToken)
    {
        var machine = activeOnly
            ? await repository.GetActiveByIdAsync(id, cancellationToken)
            : await repository.GetByIdAsync(id, cancellationToken);

        if (machine is null || string.IsNullOrWhiteSpace(machine.ImageFileName))
        {
            return null;
        }

        if (!imageStorage.Exists(machine.ImageFileName))
        {
            return null;
        }

        return new ImageStreamInfo(
            imageStorage.GetFullPath(machine.ImageFileName),
            machine.ImageContentType ?? "image/jpeg");
    }

    public static bool IsValidYouTubeUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return false;
        }

        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!AllowedYouTubeHosts.Contains(uri.Host))
        {
            return false;
        }

        var id = ExtractYouTubeId(uri);
        return id is not null && YouTubeIdRegex().IsMatch(id);
    }

    private static string? ExtractYouTubeId(Uri uri)
    {
        var host = uri.Host.ToLowerInvariant();
        var path = uri.AbsolutePath.Trim('/');

        if (host == "youtu.be")
        {
            return path.Split('/')[0];
        }

        if (path.StartsWith("embed/", StringComparison.OrdinalIgnoreCase))
        {
            return path["embed/".Length..].Split('/')[0];
        }

        if (path.Equals("watch", StringComparison.OrdinalIgnoreCase))
        {
            var query = uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries);
            foreach (var part in query)
            {
                var kv = part.Split('=', 2);
                if (kv.Length == 2 && kv[0] == "v")
                {
                    return Uri.UnescapeDataString(kv[1]);
                }
            }
        }

        return null;
    }

    private static string NormalizeDisplayName(string raw) =>
        MultiSpaceRegex().Replace(raw.Trim(), " ");

    private static string NormalizeKey(string displayName) =>
        displayName.ToUpperInvariant();

    private static MachineDto ToDto(Machine m) => new(
        m.Id,
        m.Name,
        m.MuscleGroup,
        m.ShortDescription,
        m.HowToUseSteps,
        m.YouTubeUrl,
        !string.IsNullOrEmpty(m.VideoFileName),
        m.VideoContentType,
        m.VideoSizeBytes,
        !string.IsNullOrEmpty(m.ImageFileName));

    private static AdminMachineDto ToAdminDto(Machine m) => new(
        m.Id,
        m.Name,
        m.MuscleGroup,
        m.ShortDescription,
        m.HowToUseSteps,
        m.YouTubeUrl,
        !string.IsNullOrEmpty(m.VideoFileName),
        m.VideoContentType,
        m.VideoSizeBytes,
        !string.IsNullOrEmpty(m.ImageFileName),
        m.ImageContentType,
        m.ImageSizeBytes,
        m.IsActive,
        m.CreatedAtUtc,
        m.UpdatedAtUtc);
}

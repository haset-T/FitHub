using FitHub.Api.Identity;
using FitHub.Application.DiscountOffers;
using FitHub.Domain.Entities;
using FitHub.Persistence;
using FitHub.Persistence.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FitHub.Api.Controllers;

[ApiController]
[Route("api/trainers")]
public class TrainersController(
    FitHubDbContext dbContext,
    UserManager<ApplicationUser> userManager,
    IWebHostEnvironment env) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PublicTrainerDto>>> ListPublic(
        [FromQuery] string? gender,
        [FromQuery] string? dayOfWeek,
        [FromQuery] string? time,
        [FromQuery] int? minExperience,
        CancellationToken cancellationToken)
    {
        Gender? parsedGender = null;
        if (!string.IsNullOrWhiteSpace(gender))
        {
            if (!Enum.TryParse<Gender>(gender, ignoreCase: true, out var g) || !Enum.IsDefined(typeof(Gender), g))
            {
                return Problem(
                    detail: "Gender must be Male or Female.",
                    statusCode: StatusCodes.Status400BadRequest);
            }

            parsedGender = g;
        }

        DayOfWeek? parsedDay = null;
        if (!string.IsNullOrWhiteSpace(dayOfWeek))
        {
            if (!Enum.TryParse<DayOfWeek>(dayOfWeek, ignoreCase: true, out var d) || !Enum.IsDefined(typeof(DayOfWeek), d))
            {
                return Problem(
                    detail: "Invalid dayOfWeek value.",
                    statusCode: StatusCodes.Status400BadRequest);
            }

            parsedDay = d;
        }

        TimeOnly? parsedTime = null;
        if (!string.IsNullOrWhiteSpace(time))
        {
            if (!TimeOnly.TryParse(time, out var t))
            {
                return Problem(
                    detail: "Invalid time format. Use HH:mm (e.g., 09:00).",
                    statusCode: StatusCodes.Status400BadRequest);
            }

            if (parsedDay is null)
            {
                return Problem(
                    detail: "dayOfWeek is required when filtering by time.",
                    statusCode: StatusCodes.Status400BadRequest);
            }

            parsedTime = t;
        }

        if (minExperience is < 0 or > 60)
        {
            return Problem(
                detail: "minExperience must be between 0 and 60.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var query =
            from t in dbContext.TrainerProfiles.Include(x => x.Shifts)
            join u in dbContext.Users on t.UserId equals u.Id
            where t.IsActive && u.IsActive
            select new { Trainer = t, FullName = u.FullName ?? string.Empty };

        if (parsedGender.HasValue)
        {
            query = query.Where(x => x.Trainer.Gender == parsedGender.Value);
        }

        if (minExperience.HasValue)
        {
            query = query.Where(x => x.Trainer.YearsOfExperience >= minExperience.Value);
        }

        if (parsedDay.HasValue)
        {
            if (parsedTime.HasValue)
            {
                var targetTime = parsedTime.Value;
                var targetDay = parsedDay.Value;
                query = query.Where(x => x.Trainer.Shifts.Any(s =>
                    s.DayOfWeek == targetDay && s.StartTime <= targetTime && targetTime < s.EndTime));
            }
            else
            {
                var targetDay = parsedDay.Value;
                query = query.Where(x => x.Trainer.Shifts.Any(s => s.DayOfWeek == targetDay));
            }
        }

        var today = DiscountOfferService.TodayEthiopia();
        var fee = await dbContext.TrainerFeeSettings
            .AsNoTracking()
            .Where(f => f.Id == 1)
            .Select(f => (decimal?)f.MonthlyFee)
            .FirstOrDefaultAsync(cancellationToken) ?? 0m;

        var items = await query
            .OrderBy(x => x.FullName)
            .Select(x => new
            {
                x.Trainer,
                x.FullName,
                IsFull = dbContext.TrainerAssignments.Count(a =>
                    a.TrainerProfileId == x.Trainer.Id &&
                    a.EndDate == null &&
                    a.StartDate <= today &&
                    (a.PeriodEndDate == null || a.PeriodEndDate >= today)) >= TrainerProfile.MaxClientsPerTrainer
            })
            .ToListAsync(cancellationToken);

        var result = items.Select(x => new PublicTrainerDto(
            x.Trainer.Id,
            x.FullName,
            x.Trainer.Gender,
            x.Trainer.YearsOfExperience,
            x.Trainer.Certification,
            x.Trainer.Bio,
            x.Trainer.PhotoUrl,
            x.Trainer.Shifts
                .OrderBy(s => s.DayOfWeek)
                .ThenBy(s => s.StartTime)
                .Select(s => new TrainerShiftDto(s.Id, s.DayOfWeek, s.StartTime, s.EndTime))
                .ToList(),
            x.IsFull,
            fee))
            .ToList();

        return Ok(result);
    }

    [AllowAnonymous]
    [HttpGet("fee")]
    public async Task<ActionResult<TrainerFeeDto>> GetFee(CancellationToken cancellationToken)
    {
        var setting = await dbContext.TrainerFeeSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == 1, cancellationToken);

        if (setting is null)
        {
            return Problem(
                detail: "The trainer option isn't available yet.",
                statusCode: StatusCodes.Status404NotFound);
        }

        return Ok(new TrainerFeeDto(setting.MonthlyFee));
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPut("fee")]
    public async Task<ActionResult<TrainerFeeDto>> SetFee(
        SetTrainerFeeRequest request,
        CancellationToken cancellationToken)
    {
        if (request.Price <= 0 || decimal.Round(request.Price, 2) != request.Price)
        {
            return Problem(
                detail: "The price must be greater than 0 and have at most 2 decimal places.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var setting = await dbContext.TrainerFeeSettings.FirstOrDefaultAsync(f => f.Id == 1, cancellationToken);
        if (setting is null)
        {
            setting = new TrainerFeeSetting { Id = 1, MonthlyFee = request.Price };
            dbContext.TrainerFeeSettings.Add(setting);
        }
        else
        {
            setting.MonthlyFee = request.Price;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return Ok(new TrainerFeeDto(setting.MonthlyFee));
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpGet("admin")]
    public async Task<ActionResult<IReadOnlyList<AdminTrainerDto>>> ListAdmin(CancellationToken cancellationToken)
    {
        var items = await (
            from t in dbContext.TrainerProfiles.Include(x => x.Shifts)
            join u in dbContext.Users on t.UserId equals u.Id
            orderby u.FullName
            select new AdminTrainerDto(
                t.Id,
                t.UserId,
                u.FullName ?? string.Empty,
                t.Gender,
                t.YearsOfExperience,
                t.Certification,
                t.Bio,
                t.PhotoUrl,
                t.IsActive,
                u.IsActive,
                t.Shifts
                    .OrderBy(s => s.DayOfWeek)
                    .ThenBy(s => s.StartTime)
                    .Select(s => new TrainerShiftDto(s.Id, s.DayOfWeek, s.StartTime, s.EndTime))
                    .ToList(),
                t.FitnessPhotoUrl,
                t.PendingPhotoPath != null && t.PendingPhotoPath != "",
                t.PendingFitnessPhotoPath != null && t.PendingFitnessPhotoPath != ""))
            .ToListAsync(cancellationToken);

        return Ok(items);
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPost]
    public async Task<ActionResult<AdminTrainerDto>> Create(
        CreateTrainerProfileRequest request,
        CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(typeof(Gender), request.Gender))
        {
            return Problem(detail: "Gender must be Male or Female.", statusCode: StatusCodes.Status400BadRequest);
        }

        var photoError = ValidatePhotoUrl(request.PhotoUrl);
        if (photoError is not null)
        {
            return Problem(detail: photoError, statusCode: StatusCodes.Status400BadRequest);
        }

        var user = await userManager.FindByIdAsync(request.UserId);
        if (user is null)
        {
            return Problem(detail: "Staff account not found.", statusCode: StatusCodes.Status404NotFound);
        }

        if (!user.IsActive)
        {
            return Problem(
                detail: "Cannot create a trainer profile for a deactivated staff account.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (!await userManager.IsInRoleAsync(user, Roles.Trainer))
        {
            return Problem(
                detail: "The selected staff account does not have the Trainer role.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (await dbContext.TrainerProfiles.AnyAsync(t => t.UserId == user.Id, cancellationToken))
        {
            return Problem(
                detail: "A trainer profile already exists for this staff account.",
                statusCode: StatusCodes.Status409Conflict);
        }

        var profile = new TrainerProfile
        {
            UserId = user.Id,
            Gender = request.Gender,
            YearsOfExperience = request.YearsOfExperience,
            Certification = request.Certification.Trim(),
            Bio = request.Bio.Trim(),
            PhotoUrl = string.IsNullOrWhiteSpace(request.PhotoUrl) ? null : request.PhotoUrl.Trim(),
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };

        dbContext.TrainerProfiles.Add(profile);
        await dbContext.SaveChangesAsync(cancellationToken);

        return StatusCode(
            StatusCodes.Status201Created,
            new AdminTrainerDto(
                profile.Id,
                profile.UserId,
                user.FullName ?? string.Empty,
                profile.Gender,
                profile.YearsOfExperience,
                profile.Certification,
                profile.Bio,
                profile.PhotoUrl,
                profile.IsActive,
                user.IsActive,
                []));
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<AdminTrainerDto>> Update(
        int id,
        UpdateTrainerProfileRequest request,
        CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(typeof(Gender), request.Gender))
        {
            return Problem(detail: "Gender must be Male or Female.", statusCode: StatusCodes.Status400BadRequest);
        }

        var photoError = ValidatePhotoUrl(request.PhotoUrl);
        if (photoError is not null)
        {
            return Problem(detail: photoError, statusCode: StatusCodes.Status400BadRequest);
        }

        var profile = await dbContext.TrainerProfiles
            .Include(t => t.Shifts)
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
        if (profile is null)
        {
            return Problem(detail: "Trainer profile not found.", statusCode: StatusCodes.Status404NotFound);
        }

        profile.Gender = request.Gender;
        profile.YearsOfExperience = request.YearsOfExperience;
        profile.Certification = request.Certification.Trim();
        profile.Bio = request.Bio.Trim();
        profile.PhotoUrl = string.IsNullOrWhiteSpace(request.PhotoUrl) ? null : request.PhotoUrl.Trim();

        await dbContext.SaveChangesAsync(cancellationToken);

        var user = await userManager.FindByIdAsync(profile.UserId);
        return Ok(new AdminTrainerDto(
            profile.Id,
            profile.UserId,
            user?.FullName ?? string.Empty,
            profile.Gender,
            profile.YearsOfExperience,
            profile.Certification,
            profile.Bio,
            profile.PhotoUrl,
            profile.IsActive,
            user?.IsActive ?? false,
            profile.Shifts
                .OrderBy(s => s.DayOfWeek)
                .ThenBy(s => s.StartTime)
                .Select(s => new TrainerShiftDto(s.Id, s.DayOfWeek, s.StartTime, s.EndTime))
                .ToList()));
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPost("{id:int}/deactivate")]
    public async Task<IActionResult> Deactivate(int id, CancellationToken cancellationToken)
    {
        var profile = await dbContext.TrainerProfiles.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
        if (profile is null)
        {
            return Problem(detail: "Trainer profile not found.", statusCode: StatusCodes.Status404NotFound);
        }

        if (profile.IsActive)
        {
            profile.IsActive = false;
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return NoContent();
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPost("{id:int}/reactivate")]
    public async Task<IActionResult> Reactivate(int id, CancellationToken cancellationToken)
    {
        var profile = await dbContext.TrainerProfiles.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
        if (profile is null)
        {
            return Problem(detail: "Trainer profile not found.", statusCode: StatusCodes.Status404NotFound);
        }

        if (!profile.IsActive)
        {
            profile.IsActive = true;
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return NoContent();
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPut("{id:int}/shifts")]
    public async Task<ActionResult<IReadOnlyList<TrainerShiftDto>>> SetShifts(
        int id,
        SetTrainerShiftsRequest request,
        CancellationToken cancellationToken)
    {
        var profile = await dbContext.TrainerProfiles
            .Include(t => t.Shifts)
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
        if (profile is null)
        {
            return Problem(detail: "Trainer profile not found.", statusCode: StatusCodes.Status404NotFound);
        }

        // TODO: Block replacing or removing shifts that already have clients assigned (client assignment slice).
        foreach (var shift in request.Shifts)
        {
            if (!Enum.IsDefined(typeof(DayOfWeek), shift.DayOfWeek))
            {
                return Problem(detail: "Invalid day of week.", statusCode: StatusCodes.Status400BadRequest);
            }

            if (shift.EndTime <= shift.StartTime)
            {
                return Problem(
                    detail: "Shift end time must be after start time.",
                    statusCode: StatusCodes.Status400BadRequest);
            }
        }

        foreach (var dayGroup in request.Shifts.GroupBy(s => s.DayOfWeek))
        {
            var ordered = dayGroup.OrderBy(s => s.StartTime).ToList();
            for (var i = 1; i < ordered.Count; i++)
            {
                if (ordered[i].StartTime < ordered[i - 1].EndTime)
                {
                    return Problem(
                        detail: $"Shifts on {dayGroup.Key} cannot overlap.",
                        statusCode: StatusCodes.Status400BadRequest);
                }
            }
        }

        dbContext.TrainerShifts.RemoveRange(profile.Shifts);
        var newShifts = request.Shifts.Select(s => new TrainerShift
        {
            TrainerProfileId = profile.Id,
            DayOfWeek = s.DayOfWeek,
            StartTime = s.StartTime,
            EndTime = s.EndTime
        }).ToList();

        dbContext.TrainerShifts.AddRange(newShifts);
        await dbContext.SaveChangesAsync(cancellationToken);

        return Ok(newShifts
            .OrderBy(s => s.DayOfWeek)
            .ThenBy(s => s.StartTime)
            .Select(s => new TrainerShiftDto(s.Id, s.DayOfWeek, s.StartTime, s.EndTime))
            .ToList());
    }

    private static string? ValidatePhotoUrl(string? photoUrl)
    {
        if (string.IsNullOrWhiteSpace(photoUrl))
        {
            return null;
        }

        var trimmed = photoUrl.Trim();
        if (!trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            && !trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            && !trimmed.StartsWith("/api/trainers/", StringComparison.OrdinalIgnoreCase))
        {
            return "PhotoUrl must be empty or start with http:// or https://.";
        }

        return null;
    }

    [AllowAnonymous]
    [HttpGet("{id:int}/photo/{kind}")]
    public async Task<IActionResult> GetPublicPhoto(
        int id,
        string kind,
        CancellationToken cancellationToken)
    {
        if (!TrainerPhotoStorage.IsValidKind(kind, out var normalizedKind))
        {
            return NotFound();
        }

        var profile = await dbContext.TrainerProfiles
            .AsNoTracking()
            .Where(t => t.Id == id && t.IsActive)
            .Select(t => new { t.ApprovedPhotoPath, t.ApprovedFitnessPhotoPath })
            .FirstOrDefaultAsync(cancellationToken);

        if (profile is null)
        {
            return NotFound();
        }

        var fileName = normalizedKind == TrainerPhotoStorage.KindFitness
            ? profile.ApprovedFitnessPhotoPath
            : profile.ApprovedPhotoPath;

        var fullPath = TrainerPhotoStorage.ResolveFullPath(env, fileName);
        if (fullPath is null || fileName is null)
        {
            return NotFound();
        }

        return PhysicalFile(fullPath, TrainerPhotoStorage.ContentTypeFromFileName(fileName));
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpGet("{id:int}/photo/{kind}/pending")]
    public async Task<IActionResult> GetAdminPendingPhoto(
        int id,
        string kind,
        CancellationToken cancellationToken)
    {
        if (!TrainerPhotoStorage.IsValidKind(kind, out var normalizedKind))
        {
            return NotFound();
        }

        var fileName = await dbContext.TrainerProfiles
            .AsNoTracking()
            .Where(t => t.Id == id)
            .Select(t => normalizedKind == TrainerPhotoStorage.KindFitness
                ? t.PendingFitnessPhotoPath
                : t.PendingPhotoPath)
            .FirstOrDefaultAsync(cancellationToken);

        var fullPath = TrainerPhotoStorage.ResolveFullPath(env, fileName);
        if (fullPath is null || fileName is null)
        {
            return NotFound();
        }

        return PhysicalFile(fullPath, TrainerPhotoStorage.ContentTypeFromFileName(fileName));
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPost("{id:int}/photo/{kind}/approve")]
    public async Task<IActionResult> ApprovePhoto(
        int id,
        string kind,
        CancellationToken cancellationToken)
    {
        if (!TrainerPhotoStorage.IsValidKind(kind, out var normalizedKind))
        {
            return Problem(detail: "Invalid photo kind.", statusCode: StatusCodes.Status400BadRequest);
        }

        var profile = await dbContext.TrainerProfiles.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
        if (profile is null)
        {
            return Problem(detail: "Trainer not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var nowUtc = DateTime.UtcNow;
        var version = nowUtc.Ticks;
        var label = normalizedKind == TrainerPhotoStorage.KindFitness ? "fitness photo" : "profile photo";
        string? oldApprovedFile;
        string newPublicUrl;

        if (normalizedKind == TrainerPhotoStorage.KindFitness)
        {
            if (string.IsNullOrEmpty(profile.PendingFitnessPhotoPath))
            {
                return Problem(detail: "No pending fitness photo to approve.", statusCode: StatusCodes.Status404NotFound);
            }

            oldApprovedFile = profile.ApprovedFitnessPhotoPath;
            profile.ApprovedFitnessPhotoPath = profile.PendingFitnessPhotoPath;
            newPublicUrl = TrainerPhotoStorage.BuildPublicUrl(profile.Id, normalizedKind, version);
            profile.FitnessPhotoUrl = newPublicUrl;
            profile.PendingFitnessPhotoPath = null;
            profile.PendingFitnessPhotoStatus = null;
        }
        else
        {
            if (string.IsNullOrEmpty(profile.PendingPhotoPath))
            {
                return Problem(detail: "No pending profile photo to approve.", statusCode: StatusCodes.Status404NotFound);
            }

            oldApprovedFile = profile.ApprovedPhotoPath;
            profile.ApprovedPhotoPath = profile.PendingPhotoPath;
            newPublicUrl = TrainerPhotoStorage.BuildPublicUrl(profile.Id, normalizedKind, version);
            profile.PhotoUrl = newPublicUrl;
            profile.PendingPhotoPath = null;
            profile.PendingPhotoStatus = null;
        }

        dbContext.TrainerNotifications.Add(new TrainerNotification
        {
            TrainerProfileId = profile.Id,
            Type = TrainerNotification.TypePhotoApproved,
            Title = "Photo approved",
            Message = $"Your {label} was approved and is now visible.",
            IsRead = false,
            CreatedAtUtc = nowUtc
        });

        await dbContext.SaveChangesAsync(cancellationToken);
        TrainerPhotoStorage.DeleteIfExists(env, oldApprovedFile);

        return Ok(new { kind = normalizedKind, url = newPublicUrl });
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPost("{id:int}/photo/{kind}/reject")]
    public async Task<IActionResult> RejectPhoto(
        int id,
        string kind,
        CancellationToken cancellationToken)
    {
        if (!TrainerPhotoStorage.IsValidKind(kind, out var normalizedKind))
        {
            return Problem(detail: "Invalid photo kind.", statusCode: StatusCodes.Status400BadRequest);
        }

        var profile = await dbContext.TrainerProfiles.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
        if (profile is null)
        {
            return Problem(detail: "Trainer not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var label = normalizedKind == TrainerPhotoStorage.KindFitness ? "fitness photo" : "profile photo";
        string? pendingFile;

        if (normalizedKind == TrainerPhotoStorage.KindFitness)
        {
            if (string.IsNullOrEmpty(profile.PendingFitnessPhotoPath))
            {
                return Problem(detail: "No pending fitness photo to reject.", statusCode: StatusCodes.Status404NotFound);
            }

            pendingFile = profile.PendingFitnessPhotoPath;
            profile.PendingFitnessPhotoPath = null;
            profile.PendingFitnessPhotoStatus = TrainerPhotoStorage.StatusRejected;
        }
        else
        {
            if (string.IsNullOrEmpty(profile.PendingPhotoPath))
            {
                return Problem(detail: "No pending profile photo to reject.", statusCode: StatusCodes.Status404NotFound);
            }

            pendingFile = profile.PendingPhotoPath;
            profile.PendingPhotoPath = null;
            profile.PendingPhotoStatus = TrainerPhotoStorage.StatusRejected;
        }

        dbContext.TrainerNotifications.Add(new TrainerNotification
        {
            TrainerProfileId = profile.Id,
            Type = TrainerNotification.TypePhotoRejected,
            Title = "Photo rejected",
            Message = $"Your {label} was rejected. Please upload a new photo following the photo rules.",
            IsRead = false,
            CreatedAtUtc = DateTime.UtcNow
        });

        await dbContext.SaveChangesAsync(cancellationToken);
        TrainerPhotoStorage.DeleteIfExists(env, pendingFile);

        return Ok(new { kind = normalizedKind, status = TrainerPhotoStorage.StatusRejected });
    }
}

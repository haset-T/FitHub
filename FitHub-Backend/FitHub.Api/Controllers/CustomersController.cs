using System.Security.Claims;
using FitHub.Api.Identity;
using FitHub.Api.Services;
using FitHub.Application.CustomerMemberships;
using FitHub.Application.CustomerRecords;
using FitHub.Application.DiscountOffers;
using FitHub.Domain.Entities;
using FitHub.Persistence;
using FitHub.Persistence.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FitHub.Api.Controllers;

public sealed record MyPaymentDto(
    int Id,
    decimal AmountPaid,
    string Currency,
    string PaymentMethod,
    string Status,
    string? PackageName,
    string? TxRef,
    DateTime CreatedAtUtc,
    DateTime? PaidAtUtc);

public sealed record MyTrainerShiftDto(
    int Id,
    DayOfWeek DayOfWeek,
    TimeOnly StartTime,
    TimeOnly EndTime);

public sealed record MyTrainerDto(
    int TrainerProfileId,
    string FullName,
    string Gender,
    int YearsOfExperience,
    string? Certification,
    string? Bio,
    string? PhotoUrl,
    DateOnly StartDate,
    DateOnly? PeriodEndDate,
    IReadOnlyList<MyTrainerShiftDto> Shifts);

public sealed record MyCheckInItemDto(
    int Id,
    DateOnly CheckInDate,
    DateTime CheckedInAtUtc,
    string SourceType,
    string Method,
    bool IsTrainingSession);

public sealed record MyCheckInsResponseDto(
    int ThisMonthCount,
    int TotalCount,
    IReadOnlyList<MyCheckInItemDto> Items);

public sealed record StreakHistoryItemDto(
    string Type,
    int Count,
    DateOnly StartDate,
    DateOnly EndDate);

public sealed record MyStreaksDto(
    int DailyCurrent,
    int DailyBest,
    bool DailyAtRisk,
    string? DailyWarning,
    int WeeklyCurrent,
    int WeeklyBest,
    bool WeeklyAtRisk,
    string? WeeklyWarning,
    IReadOnlyList<StreakHistoryItemDto> PastStreaks);

public sealed record MyProfileDto(
    string FullName,
    string Phone,
    string Email,
    string UserName,
    string? PhotoUrl);

public sealed record UpdateMyProfileRequest(
    string? FullName,
    string? Phone);

public sealed record ChangeMyPasswordRequest(
    string? CurrentPassword,
    string? NewPassword,
    string? ConfirmPassword);

[ApiController]
[Route("api/customers")]
[Authorize(Roles = Roles.Customer)]
public class CustomersController(
    CustomerMembershipService service,
    FitHubDbContext dbContext,
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    IWebHostEnvironment env,
    IConfiguration configuration) : ControllerBase
{
    [HttpGet("me/memberships")]
    public async Task<ActionResult<IReadOnlyList<MyMembershipDto>>> GetMyMemberships(
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        var memberships = await service.GetMyMembershipsAsync(userId, cancellationToken);
        return Ok(memberships);
    }

    [HttpGet("me/payments")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<IReadOnlyList<MyPaymentDto>>> GetMyPayments(
        CancellationToken cancellationToken)
    {
        var customerId = await ResolveCustomerIdAsync(cancellationToken);
        if (customerId is null)
        {
            return Ok(Array.Empty<MyPaymentDto>());
        }

        var payments = await dbContext.Payments
            .AsNoTracking()
            .Where(p => p.CustomerRecordId == customerId.Value)
            .OrderByDescending(p => p.PaidAtUtc ?? p.CreatedAtUtc)
            .ThenByDescending(p => p.Id)
            .Select(p => new MyPaymentDto(
                p.Id,
                p.AmountPaid,
                p.Currency,
                p.PaymentMethod.ToString(),
                p.Status.ToString(),
                p.CustomerMembership != null
                    ? p.CustomerMembership.MembershipPackage.Name
                    : null,
                p.TxRef,
                DateTime.SpecifyKind(p.CreatedAtUtc, DateTimeKind.Utc),
                p.PaidAtUtc.HasValue ? DateTime.SpecifyKind(p.PaidAtUtc.Value, DateTimeKind.Utc) : null))
            .ToListAsync(cancellationToken);

        return Ok(payments);
    }

    [HttpGet("me/trainer")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<MyTrainerDto>> GetMyTrainer(
        CancellationToken cancellationToken)
    {
        var customerId = await ResolveCustomerIdAsync(cancellationToken);
        if (customerId is null)
        {
            return NoContent();
        }

        var today = DiscountOfferService.TodayEthiopia();
        var assignment = await (
            from a in dbContext.TrainerAssignments.AsNoTracking()
            join t in dbContext.TrainerProfiles.AsNoTracking().Include(x => x.Shifts) on a.TrainerProfileId equals t.Id
            join u in dbContext.Users.AsNoTracking() on t.UserId equals u.Id
            where a.CustomerRecordId == customerId.Value
                && a.EndDate == null
                && a.StartDate <= today
                && (a.PeriodEndDate == null || a.PeriodEndDate >= today)
                && t.IsActive
            orderby a.StartDate descending, a.Id descending
            select new
            {
                TrainerProfileId = t.Id,
                FullName = u.FullName ?? u.UserName ?? "Trainer",
                t.Gender,
                t.YearsOfExperience,
                t.Certification,
                t.Bio,
                t.PhotoUrl,
                a.StartDate,
                a.PeriodEndDate,
                t.Shifts
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (assignment is null)
        {
            return NoContent();
        }

        var shifts = assignment.Shifts
            .OrderBy(s => s.DayOfWeek)
            .ThenBy(s => s.StartTime)
            .Select(s => new MyTrainerShiftDto(s.Id, s.DayOfWeek, s.StartTime, s.EndTime))
            .ToList();

        return Ok(new MyTrainerDto(
            assignment.TrainerProfileId,
            assignment.FullName,
            assignment.Gender.ToString(),
            assignment.YearsOfExperience,
            assignment.Certification,
            assignment.Bio,
            assignment.PhotoUrl,
            assignment.StartDate,
            assignment.PeriodEndDate,
            shifts));
    }

    [HttpGet("me/check-ins")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<MyCheckInsResponseDto>> GetMyCheckIns(
        [FromQuery] int limit = 100,
        CancellationToken cancellationToken = default)
    {
        var customerId = await ResolveCustomerIdAsync(cancellationToken);
        if (customerId is null)
        {
            return Ok(new MyCheckInsResponseDto(0, 0, []));
        }

        var today = DiscountOfferService.TodayEthiopia();
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var safeLimit = Math.Clamp(limit, 1, 500);

        var baseQuery = dbContext.CheckIns
            .AsNoTracking()
            .Where(ci => ci.CustomerRecordId == customerId.Value && ci.UndoneAtUtc == null);

        var totalCount = await baseQuery.CountAsync(cancellationToken);
        var thisMonthCount = await baseQuery
            .CountAsync(ci => ci.CheckInDate >= monthStart && ci.CheckInDate <= today, cancellationToken);

        var items = await baseQuery
            .OrderByDescending(ci => ci.CheckInDate)
            .ThenByDescending(ci => ci.CheckedInAtUtc)
            .Take(safeLimit)
            .Select(ci => new MyCheckInItemDto(
                ci.Id,
                ci.CheckInDate,
                ci.CheckedInAtUtc,
                ci.SourceType.ToString(),
                ci.Method.ToString(),
                ci.IsTrainingSession))
            .ToListAsync(cancellationToken);

        return Ok(new MyCheckInsResponseDto(thisMonthCount, totalCount, items));
    }

    [HttpGet("me/streaks")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<MyStreaksDto>> GetMyStreaks(CancellationToken cancellationToken)
    {
        var customerId = await ResolveCustomerIdAsync(cancellationToken);
        if (customerId is null)
        {
            return Ok(new MyStreaksDto(0, 0, false, null, 0, 0, false, null, []));
        }

        var today = DiscountOfferService.TodayEthiopia();

        var visitDates = (await dbContext.CheckIns
            .AsNoTracking()
            .Where(ci => ci.CustomerRecordId == customerId.Value && ci.UndoneAtUtc == null && ci.CheckInDate <= today)
            .Select(ci => ci.CheckInDate)
            .Distinct()
            .OrderBy(d => d)
            .ToListAsync(cancellationToken));

        var memberships = await dbContext.CustomerMemberships
            .AsNoTracking()
            .Where(m => m.CustomerRecordId == customerId.Value && m.Status != CustomerMembershipStatus.Cancelled)
            .OrderBy(m => m.StartDate)
            .ToListAsync(cancellationToken);

        var membershipIds = memberships.Select(m => m.Id).ToList();
        var freezes = await dbContext.MembershipFreezes
            .AsNoTracking()
            .Where(f => membershipIds.Contains(f.CustomerMembershipId))
            .ToListAsync(cancellationToken);

        // Build set of paused days (frozen days + 5-day expiry grace window after a membership ends).
        var pausedDays = new HashSet<DateOnly>();
        foreach (var f in freezes)
        {
            var effectiveEnd = f.UnfrozenAtUtc.HasValue
                ? DateOnly.FromDateTime(f.UnfrozenAtUtc.Value.AddHours(3))
                : f.EndDate;
            for (var d = f.StartDate; d <= effectiveEnd; d = d.AddDays(1))
            {
                pausedDays.Add(d);
            }
        }
        foreach (var m in memberships)
        {
            if (m.EndDate < today)
            {
                var graceEnd = m.EndDate.AddDays(5);
                var nextRenewal = memberships.FirstOrDefault(x => x.StartDate > m.EndDate && x.StartDate <= graceEnd);
                var pauseUntil = nextRenewal is not null ? nextRenewal.StartDate : graceEnd;
                for (var d = m.EndDate.AddDays(1); d <= pauseUntil; d = d.AddDays(1))
                {
                    pausedDays.Add(d);
                }
            }
        }

        // Daily streaks: consecutive runs of distinct visit days where gaps of > 3 non-paused days reset the run.
        var pastStreaks = new List<StreakHistoryItemDto>();
        int dailyBest = 0;
        int dailyCurrent = 0;
        int missedSinceLast = 0;
        bool dailyAtRisk = false;
        string? dailyWarning = null;

        if (visitDates.Count > 0)
        {
            var runStart = visitDates[0];
            var runEnd = visitDates[0];
            var runCount = 1;

            for (var i = 1; i < visitDates.Count; i++)
            {
                var prev = visitDates[i - 1];
                var curr = visitDates[i];
                var nonPausedMissed = 0;
                for (var d = prev.AddDays(1); d < curr; d = d.AddDays(1))
                {
                    if (!pausedDays.Contains(d)) nonPausedMissed++;
                }

                if (nonPausedMissed <= 3)
                {
                    runCount++;
                    runEnd = curr;
                }
                else
                {
                    dailyBest = Math.Max(dailyBest, runCount);
                    pastStreaks.Add(new StreakHistoryItemDto("Daily", runCount, runStart, runEnd));
                    runStart = curr;
                    runEnd = curr;
                    runCount = 1;
                }
            }

            dailyBest = Math.Max(dailyBest, runCount);

            // Check gap from last visit to today.
            for (var d = runEnd.AddDays(1); d <= today; d = d.AddDays(1))
            {
                if (!pausedDays.Contains(d)) missedSinceLast++;
            }

            if (missedSinceLast <= 3)
            {
                dailyCurrent = runCount;
                if (missedSinceLast >= 2)
                {
                    dailyAtRisk = true;
                    dailyWarning = missedSinceLast == 3
                        ? "Check in today to keep your daily streak!"
                        : "You have missed 2 days — check in soon to keep your streak.";
                }
            }
            else
            {
                pastStreaks.Add(new StreakHistoryItemDto("Daily", runCount, runStart, runEnd));
            }
        }

        // Weekly streaks (Monday–Sunday). Current week doesn't break it until it ends.
        DateOnly MondayOf(DateOnly date)
        {
            var diff = date.DayOfWeek == DayOfWeek.Sunday ? -6 : 1 - (int)date.DayOfWeek;
            return date.AddDays(diff);
        }

        var visitWeeks = visitDates.Select(MondayOf).Distinct().OrderBy(w => w).ToList();
        var currentWeekMonday = MondayOf(today);
        int weeklyBest = 0;
        int weeklyCurrent = 0;
        bool weeklyAtRisk = false;
        string? weeklyWarning = null;

        if (visitWeeks.Count > 0)
        {
            var wStart = visitWeeks[0];
            var wEnd = visitWeeks[0];
            var wCount = 1;

            for (var i = 1; i < visitWeeks.Count; i++)
            {
                if (visitWeeks[i] == wEnd.AddDays(7))
                {
                    wCount++;
                    wEnd = visitWeeks[i];
                }
                else
                {
                    weeklyBest = Math.Max(weeklyBest, wCount);
                    pastStreaks.Add(new StreakHistoryItemDto("Weekly", wCount, wStart, wEnd.AddDays(6)));
                    wStart = visitWeeks[i];
                    wEnd = visitWeeks[i];
                    wCount = 1;
                }
            }

            weeklyBest = Math.Max(weeklyBest, wCount);

            if (wEnd == currentWeekMonday || wEnd == currentWeekMonday.AddDays(-7))
            {
                weeklyCurrent = wCount;
                if (wEnd == currentWeekMonday.AddDays(-7) && today.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
                {
                    weeklyAtRisk = true;
                    weeklyWarning = "Visit before Sunday ends to keep your weekly streak!";
                }
            }
            else
            {
                pastStreaks.Add(new StreakHistoryItemDto("Weekly", wCount, wStart, wEnd.AddDays(6)));
            }
        }

        var recentPast = pastStreaks
            .OrderByDescending(p => p.EndDate)
            .Take(10)
            .ToList();

        return Ok(new MyStreaksDto(
            dailyCurrent,
            dailyBest,
            dailyAtRisk,
            dailyWarning,
            weeklyCurrent,
            weeklyBest,
            weeklyAtRisk,
            weeklyWarning,
            recentPast));
    }

    [HttpGet("me/profile")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<MyProfileDto>> GetMyProfile(
        CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return Unauthorized();
        }

        var customer = await dbContext.CustomerRecords
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.UserId == user.Id, cancellationToken);

        if (customer is null)
        {
            return Problem(detail: "Customer record not found.", statusCode: StatusCodes.Status404NotFound);
        }

        return Ok(new MyProfileDto(
            customer.FullName,
            customer.Phone,
            user.Email ?? customer.Email ?? string.Empty,
            user.UserName ?? string.Empty,
            string.IsNullOrWhiteSpace(customer.PhotoUrl) ? null : "/api/customers/me/photo"));
    }

    [HttpGet("me/photo")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> GetMyPhoto(CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        var fileName = await dbContext.CustomerRecords
            .AsNoTracking()
            .Where(c => c.UserId == userId)
            .Select(c => c.PhotoUrl)
            .FirstOrDefaultAsync(cancellationToken);

        var path = CustomerPhotoStorage.ResolvePath(env, configuration, fileName);
        if (path is null)
        {
            return NotFound();
        }

        return PhysicalFile(path, CustomerPhotoStorage.GetContentType(path));
    }

    [HttpPost("me/photo")]
    [RequestSizeLimit(CustomerPhotoStorage.MaxRequestBodyBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = CustomerPhotoStorage.MaxRequestBodyBytes)]
    public async Task<IActionResult> UploadMyPhoto(
        IFormFile? file,
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        var customer = await dbContext.CustomerRecords
            .FirstOrDefaultAsync(c => c.UserId == userId, cancellationToken);

        if (customer is null)
        {
            return Problem(detail: "Customer record not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var (fileName, error) = await CustomerPhotoStorage.SaveAsync(env, configuration, file, cancellationToken);
        if (error is not null || fileName is null)
        {
            return Problem(detail: error ?? "Could not save photo.", statusCode: StatusCodes.Status400BadRequest);
        }

        var previous = customer.PhotoUrl;
        customer.PhotoUrl = fileName;
        await dbContext.SaveChangesAsync(cancellationToken);

        CustomerPhotoStorage.DeleteIfExists(env, configuration, previous);

        return Ok(new { photoUrl = "/api/customers/me/photo" });
    }

    [HttpDelete("me/photo")]
    public async Task<IActionResult> DeleteMyPhoto(CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        var customer = await dbContext.CustomerRecords
            .FirstOrDefaultAsync(c => c.UserId == userId, cancellationToken);

        if (customer is null)
        {
            return Problem(detail: "Customer record not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var previous = customer.PhotoUrl;
        customer.PhotoUrl = null;
        await dbContext.SaveChangesAsync(cancellationToken);

        CustomerPhotoStorage.DeleteIfExists(env, configuration, previous);

        return NoContent();
    }

    [HttpPut("me/profile")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<MyProfileDto>> UpdateMyProfile(
        UpdateMyProfileRequest request,
        CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return Unauthorized();
        }

        var fullName = (request.FullName ?? string.Empty).Trim();
        var rawPhone = (request.Phone ?? string.Empty).Trim();

        var fieldErrors = new Dictionary<string, string>(StringComparer.Ordinal);
        if (string.IsNullOrEmpty(fullName))
        {
            fieldErrors["fullName"] = "Full name is required.";
        }
        else if (fullName.Length > 100)
        {
            fieldErrors["fullName"] = "Full name must be at most 100 characters.";
        }

        var normalizedPhone = CustomerRecordService.NormalizeEthiopianPhone(rawPhone);
        if (normalizedPhone is null)
        {
            fieldErrors["phone"] = "Please enter a valid Ethiopian phone number (e.g., 09XXXXXXXX, 07XXXXXXXX, or +2519XXXXXXXX).";
        }

        if (fieldErrors.Count > 0)
        {
            return ValidationError(fieldErrors);
        }

        var customer = await dbContext.CustomerRecords
            .FirstOrDefaultAsync(c => c.UserId == user.Id, cancellationToken);

        if (customer is null)
        {
            return Problem(detail: "Customer record not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var phoneTaken = await dbContext.CustomerRecords
            .AsNoTracking()
            .AnyAsync(c => c.Phone == normalizedPhone && c.Id != customer.Id, cancellationToken);

        if (phoneTaken)
        {
            return Problem(
                detail: "Another customer account already uses this phone number.",
                statusCode: StatusCodes.Status409Conflict);
        }

        customer.FullName = fullName;
        customer.Phone = normalizedPhone!;
        user.FullName = fullName;

        await dbContext.SaveChangesAsync(cancellationToken);
        await userManager.UpdateAsync(user);

        return Ok(new MyProfileDto(
            customer.FullName,
            customer.Phone,
            user.Email ?? customer.Email ?? string.Empty,
            user.UserName ?? string.Empty,
            string.IsNullOrWhiteSpace(customer.PhotoUrl) ? null : "/api/customers/me/photo"));
    }

    [HttpPost("me/password")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> ChangeMyPassword(
        ChangeMyPasswordRequest request)
    {
        var currentPassword = request.CurrentPassword ?? string.Empty;
        var newPassword = request.NewPassword ?? string.Empty;
        var confirmPassword = request.ConfirmPassword ?? string.Empty;

        var fieldErrors = new Dictionary<string, string>(StringComparer.Ordinal);
        if (string.IsNullOrEmpty(currentPassword))
        {
            fieldErrors["currentPassword"] = "Current password is required.";
        }
        if (string.IsNullOrEmpty(newPassword))
        {
            fieldErrors["newPassword"] = "New password is required.";
        }
        if (string.IsNullOrEmpty(confirmPassword))
        {
            fieldErrors["confirmPassword"] = "Please confirm your new password.";
        }
        else if (!string.IsNullOrEmpty(newPassword) && newPassword != confirmPassword)
        {
            fieldErrors["confirmPassword"] = "Passwords do not match.";
        }

        if (fieldErrors.Count > 0)
        {
            return ValidationError(fieldErrors);
        }

        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return Unauthorized();
        }

        if (await userManager.IsLockedOutAsync(user))
        {
            return Problem(
                detail: "Too many failed attempts. Please try again in a few minutes.",
                statusCode: StatusCodes.Status429TooManyRequests);
        }

        var check = await signInManager.CheckPasswordSignInAsync(
            user,
            currentPassword,
            lockoutOnFailure: true);

        if (!check.Succeeded)
        {
            if (check.IsLockedOut)
            {
                return Problem(
                    detail: "Too many failed attempts. Please try again in a few minutes.",
                    statusCode: StatusCodes.Status429TooManyRequests);
            }

            return ValidationError(new Dictionary<string, string>
            {
                ["currentPassword"] = "Current password is incorrect."
            });
        }

        if (string.Equals(newPassword, currentPassword, StringComparison.Ordinal))
        {
            return ValidationError(new Dictionary<string, string>
            {
                ["newPassword"] = "New password must be different from your current password."
            });
        }

        var result = await userManager.ChangePasswordAsync(user, currentPassword, newPassword);
        if (!result.Succeeded)
        {
            return Problem(
                detail: string.Join(" ", result.Errors.Select(e => e.Description)),
                statusCode: StatusCodes.Status400BadRequest);
        }

        return NoContent();
    }

    private async Task<int?> ResolveCustomerIdAsync(CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return null;
        }

        return await dbContext.CustomerRecords
            .AsNoTracking()
            .Where(c => c.UserId == userId)
            .Select(c => (int?)c.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    private ActionResult ValidationError(Dictionary<string, string> errors)
    {
        return BadRequest(new ProblemDetails
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Validation failed",
            Detail = errors.Values.First(),
            Extensions = { ["errors"] = errors }
        });
    }
}

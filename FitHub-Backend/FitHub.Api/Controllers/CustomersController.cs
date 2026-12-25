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
                p.CreatedAtUtc,
                p.PaidAtUtc))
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

using System.Security.Claims;
using FitHub.Api.Identity;
using FitHub.Application.Reception;
using FitHub.Domain.Entities;
using FitHub.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FitHub.Api.Controllers;

[ApiController]
[Route("api/reception")]
public class ReceptionController(
    ReceptionDashboardService service,
    FitHubDbContext dbContext) : ControllerBase
{
    [Authorize(Roles = Roles.Receptionist)]
    [HttpGet("dashboard")]
    public async Task<ActionResult<ReceptionDashboardDto>> GetDashboard(CancellationToken cancellationToken)
    {
        var dashboard = await service.GetDashboardAsync(cancellationToken);
        return Ok(dashboard);
    }

    [Authorize(Roles = Roles.Receptionist)]
    [HttpGet("trainers/specialties")]
    public async Task<ActionResult<IReadOnlyList<string>>> GetTrainerSpecialties(
        CancellationToken cancellationToken)
    {
        var raw = await dbContext.TrainerProfiles
            .AsNoTracking()
            .Select(t => t.Certification)
            .ToListAsync(cancellationToken);

        var specialties = raw
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => s.Trim())
            .GroupBy(s => s, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.OrderBy(s => s, StringComparer.Ordinal).First())
            .OrderBy(s => s, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return Ok(specialties);
    }

    [Authorize(Roles = Roles.Receptionist)]
    [HttpGet("trainers")]
    public async Task<ActionResult<IReadOnlyList<ReceptionTrainerDto>>> GetTrainers(
        [FromQuery] string? search,
        [FromQuery] string? specialty,
        [FromQuery] string? dayOfWeek,
        [FromQuery] string? gender,
        [FromQuery] string? sort,
        [FromQuery] bool includeInactive = false,
        [FromQuery] int limit = 50,
        CancellationToken cancellationToken = default)
    {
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

        Gender? parsedGender = null;
        if (!string.IsNullOrWhiteSpace(gender))
        {
            if (!Enum.TryParse<Gender>(gender, ignoreCase: true, out var g) || !Enum.IsDefined(typeof(Gender), g))
            {
                return Problem(
                    detail: "Invalid gender value.",
                    statusCode: StatusCodes.Status400BadRequest);
            }

            parsedGender = g;
        }

        var safeLimit = Math.Clamp(limit, 1, 100);
        var trimmedSearch = search?.Trim().ToLowerInvariant();
        var trimmedSpecialty = specialty?.Trim().ToLowerInvariant();
        var sortByFewest = string.Equals(sort, "fewestClients", StringComparison.OrdinalIgnoreCase);

        var today = GymToday();
        var query =
            from t in dbContext.TrainerProfiles.AsNoTracking()
            join u in dbContext.Users.AsNoTracking() on t.UserId equals u.Id
            select new
            {
                t.Id,
                FullName = u.FullName ?? string.Empty,
                t.Gender,
                t.Certification,
                t.YearsOfExperience,
                t.PhotoUrl,
                IsActive = t.IsActive && u.IsActive,
                u.PhoneNumber,
                Shifts = t.Shifts
                    .OrderBy(s => s.DayOfWeek)
                    .ThenBy(s => s.StartTime)
                    .Select(s => new ReceptionTrainerShiftDto(s.Id, s.DayOfWeek, s.StartTime, s.EndTime))
                    .ToList(),
                HasDayShift = parsedDay == null || t.Shifts.Any(s => s.DayOfWeek == parsedDay.Value),
                ActiveClientCount = dbContext.TrainerAssignments.Count(a =>
                    a.TrainerProfileId == t.Id &&
                    a.EndDate == null &&
                    a.StartDate <= today &&
                    (a.PeriodEndDate == null || a.PeriodEndDate >= today)),
                UpcomingClientCount = dbContext.TrainerAssignments.Count(a =>
                    a.TrainerProfileId == t.Id &&
                    a.EndDate == null &&
                    a.StartDate > today)
            };

        if (!includeInactive)
        {
            query = query.Where(x => x.IsActive);
        }

        if (!string.IsNullOrEmpty(trimmedSearch))
        {
            query = query.Where(x =>
                x.FullName.ToLower().Contains(trimmedSearch) ||
                x.Certification.ToLower().Contains(trimmedSearch));
        }

        if (!string.IsNullOrEmpty(trimmedSpecialty))
        {
            query = query.Where(x => x.Certification.Trim().ToLower() == trimmedSpecialty);
        }

        if (parsedDay.HasValue)
        {
            query = query.Where(x => x.HasDayShift);
        }

        if (parsedGender.HasValue)
        {
            query = query.Where(x => x.Gender == parsedGender.Value);
        }

        var ordered = sortByFewest
            ? query.OrderBy(x => x.ActiveClientCount).ThenBy(x => x.FullName).ThenBy(x => x.Id)
            : query.OrderBy(x => x.FullName).ThenBy(x => x.Id);

        var rows = await ordered
            .Take(safeLimit)
            .ToListAsync(cancellationToken);

        var trainers = rows
            .Select(x => new ReceptionTrainerDto(
                x.Id,
                x.FullName,
                x.Certification,
                x.YearsOfExperience,
                x.PhotoUrl,
                x.IsActive,
                x.PhoneNumber,
                x.Shifts,
                x.ActiveClientCount,
                Enum.IsDefined(typeof(Gender), x.Gender) ? x.Gender.ToString() : null,
                x.UpcomingClientCount,
                TrainerProfile.MaxClientsPerTrainer,
                TrainerProfile.BusyClientWarningThreshold,
                TrainerProfile.MaxStartDaysAhead))
            .ToList();

        return Ok(trainers);
    }

    [Authorize(Roles = Roles.Receptionist)]
    [HttpGet("customers/{customerId:int}/trainer")]
    public async Task<ActionResult<ReceptionTrainerAssignmentDto>> GetCustomerTrainer(
        int customerId,
        CancellationToken cancellationToken)
    {
        var customerExists = await dbContext.CustomerRecords
            .AsNoTracking()
            .AnyAsync(c => c.Id == customerId, cancellationToken);
        if (!customerExists)
        {
            return Problem(detail: "Customer not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var assignment = await (
            from a in dbContext.TrainerAssignments.AsNoTracking()
            join c in dbContext.CustomerRecords.AsNoTracking() on a.CustomerRecordId equals c.Id
            join t in dbContext.TrainerProfiles.AsNoTracking() on a.TrainerProfileId equals t.Id
            join u in dbContext.Users.AsNoTracking() on t.UserId equals u.Id
            where a.CustomerRecordId == customerId && a.EndDate == null
            select new ReceptionTrainerAssignmentDto(
                a.Id,
                c.Id,
                c.FullName,
                t.Id,
                u.FullName ?? string.Empty,
                t.Certification,
                t.IsActive && u.IsActive,
                a.StartDate,
                a.EndDate,
                a.Note,
                a.PeriodEndDate))
            .FirstOrDefaultAsync(cancellationToken);

        if (assignment is null)
        {
            return NoContent();
        }

        return Ok(assignment);
    }

    [Authorize(Roles = Roles.Receptionist)]
    [HttpPost("trainer-assignments")]
    public async Task<ActionResult<ReceptionTrainerAssignmentDto>> AssignTrainer(
        AssignTrainerRequest request,
        CancellationToken cancellationToken)
    {
        var actorId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(actorId))
        {
            return Unauthorized();
        }

        var note = NormalizeNote(request.Note);
        if (note is not null && note.Length > 300)
        {
            return Problem(detail: "Note must be at most 300 characters.", statusCode: StatusCodes.Status400BadRequest);
        }

        var customer = await dbContext.CustomerRecords
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == request.CustomerRecordId, cancellationToken);
        if (customer is null)
        {
            return Problem(detail: "Customer not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var trainer = await (
            from t in dbContext.TrainerProfiles.AsNoTracking()
            join u in dbContext.Users.AsNoTracking() on t.UserId equals u.Id
            where t.Id == request.TrainerProfileId
            select new
            {
                t.Id,
                FullName = u.FullName ?? string.Empty,
                t.Gender,
                t.Certification,
                IsActive = t.IsActive && u.IsActive
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (trainer is null)
        {
            return Problem(detail: "Trainer not found.", statusCode: StatusCodes.Status404NotFound);
        }

        if (!trainer.IsActive)
        {
            return Problem(
                detail: "This trainer is inactive and cannot be assigned.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var today = GymToday();
        var startDate = request.StartDate ?? today;
        var maxStartDate = today.AddDays(TrainerProfile.MaxStartDaysAhead);
        if (startDate < today || startDate > maxStartDate)
        {
            return Problem(
                detail: $"Trainer subscription start date must be between {today:yyyy-MM-dd} and {maxStartDate:yyyy-MM-dd}.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var coveringMembership = await dbContext.CustomerMemberships
            .AsNoTracking()
            .Where(m =>
                m.CustomerRecordId == customer.Id &&
                (m.Status == CustomerMembershipStatus.Active || m.Status == CustomerMembershipStatus.Scheduled) &&
                m.StartDate <= startDate &&
                m.EndDate >= startDate)
            .OrderByDescending(m => m.EndDate)
            .FirstOrDefaultAsync(cancellationToken);

        if (coveringMembership is null)
        {
            return Problem(
                detail: "The selected start date must be within an active or scheduled membership.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var periodEndDate = startDate.AddDays(29);
        if (coveringMembership.EndDate < periodEndDate && !request.ConfirmMembershipEndsBeforePeriod)
        {
            return Problem(
                detail: $"The customer's membership ends on {coveringMembership.EndDate:yyyy-MM-dd}, before the trainer subscription ends on {periodEndDate:yyyy-MM-dd}. Please confirm to continue.",
                statusCode: StatusCodes.Status409Conflict);
        }

        var hasActive = await dbContext.TrainerAssignments
            .AsNoTracking()
            .AnyAsync(a =>
                a.CustomerRecordId == customer.Id &&
                (a.EndDate == null ||
                 (a.PeriodEndDate != null && a.StartDate <= periodEndDate && a.PeriodEndDate >= startDate)),
                cancellationToken);
        if (hasActive)
        {
            return Problem(
                detail: "This customer already has an active or overlapping trainer subscription. Use Change trainer instead.",
                statusCode: StatusCodes.Status409Conflict);
        }

        var overlappingCount = await dbContext.TrainerAssignments
            .AsNoTracking()
            .Where(a => a.TrainerProfileId == trainer.Id)
            .Where(TrainerAssignmentRules.OverlapsPeriod(startDate, periodEndDate))
            .CountAsync(cancellationToken);

        if (overlappingCount >= TrainerProfile.MaxClientsPerTrainer)
        {
            return Problem(
                detail: $"This trainer is full ({overlappingCount}/{TrainerProfile.MaxClientsPerTrainer} overlapping clients). Please choose another trainer.",
                statusCode: StatusCodes.Status409Conflict);
        }

        var assignment = new TrainerAssignment
        {
            CustomerRecordId = customer.Id,
            TrainerProfileId = trainer.Id,
            StartDate = startDate,
            PeriodEndDate = periodEndDate,
            EndDate = null,
            AssignedByUserId = actorId,
            CreatedAtUtc = DateTime.UtcNow,
            Note = note
        };

        dbContext.TrainerAssignments.Add(assignment);
        dbContext.StaffAuditLogs.Add(BuildAuditLog(
            actorId,
            customer,
            "TrainerAssigned",
            $"Assigned trainer {trainer.FullName} from {startDate:yyyy-MM-dd} to {periodEndDate:yyyy-MM-dd}."));

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);

            dbContext.TrainerNotifications.Add(new TrainerNotification
            {
                TrainerProfileId = trainer.Id,
                CustomerRecordId = customer.Id,
                TrainerAssignmentId = assignment.Id,
                Type = TrainerNotification.TypeClientAssigned,
                Title = "New client assigned",
                Message = $"{customer.FullName} was assigned to you from {startDate:yyyy-MM-dd} to {periodEndDate:yyyy-MM-dd}.",
                IsRead = false,
                CreatedAtUtc = DateTime.UtcNow
            });
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return Problem(
                detail: "This customer already has an active trainer. Use Change trainer instead.",
                statusCode: StatusCodes.Status409Conflict);
        }

        return StatusCode(
            StatusCodes.Status201Created,
            new ReceptionTrainerAssignmentDto(
                assignment.Id,
                customer.Id,
                customer.FullName,
                trainer.Id,
                trainer.FullName,
                trainer.Certification,
                trainer.IsActive,
                assignment.StartDate,
                assignment.EndDate,
                assignment.Note,
                assignment.PeriodEndDate));
    }

    [Authorize(Roles = Roles.Receptionist)]
    [HttpPut("customers/{customerId:int}/trainer")]
    public async Task<ActionResult<ReceptionTrainerAssignmentDto>> ChangeTrainer(
        int customerId,
        ChangeTrainerRequest request,
        CancellationToken cancellationToken)
    {
        var actorId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(actorId))
        {
            return Unauthorized();
        }

        var note = NormalizeNote(request.Note);
        if (note is not null && note.Length > 300)
        {
            return Problem(detail: "Note must be at most 300 characters.", statusCode: StatusCodes.Status400BadRequest);
        }

        var customer = await dbContext.CustomerRecords
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == customerId, cancellationToken);
        if (customer is null)
        {
            return Problem(detail: "Customer not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var current = await dbContext.TrainerAssignments
            .FirstOrDefaultAsync(a => a.CustomerRecordId == customerId && a.EndDate == null, cancellationToken);
        if (current is null)
        {
            return Problem(
                detail: "This customer does not have an active trainer.",
                statusCode: StatusCodes.Status404NotFound);
        }

        if (current.TrainerProfileId == request.TrainerProfileId)
        {
            return Problem(
                detail: "This customer already has this trainer.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var newTrainer = await (
            from t in dbContext.TrainerProfiles.AsNoTracking()
            join u in dbContext.Users.AsNoTracking() on t.UserId equals u.Id
            where t.Id == request.TrainerProfileId
            select new
            {
                t.Id,
                FullName = u.FullName ?? string.Empty,
                t.Gender,
                t.Certification,
                IsActive = t.IsActive && u.IsActive
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (newTrainer is null)
        {
            return Problem(detail: "Trainer not found.", statusCode: StatusCodes.Status404NotFound);
        }

        if (!newTrainer.IsActive)
        {
            return Problem(
                detail: "This trainer is inactive and cannot be assigned.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var oldTrainerName = await (
            from t in dbContext.TrainerProfiles.AsNoTracking()
            join u in dbContext.Users.AsNoTracking() on t.UserId equals u.Id
            where t.Id == current.TrainerProfileId
            select u.FullName ?? string.Empty)
            .FirstOrDefaultAsync(cancellationToken) ?? "Unknown trainer";

        var today = GymToday();
        var nextStartDate = today;
        if (request.StartDate.HasValue)
        {
            var maxStartDate = today.AddDays(TrainerProfile.MaxStartDaysAhead);
            if (request.StartDate.Value < today || request.StartDate.Value > maxStartDate)
            {
                return Problem(
                    detail: $"Trainer subscription start date must be between {today:yyyy-MM-dd} and {maxStartDate:yyyy-MM-dd}.",
                    statusCode: StatusCodes.Status400BadRequest);
            }

            nextStartDate = request.StartDate.Value;
        }

        var overlapEnd = current.PeriodEndDate ?? nextStartDate.AddDays(29);
        var overlappingCount = await dbContext.TrainerAssignments
            .AsNoTracking()
            .Where(a => a.TrainerProfileId == newTrainer.Id && a.CustomerRecordId != customerId)
            .Where(TrainerAssignmentRules.OverlapsPeriod(nextStartDate, overlapEnd))
            .CountAsync(cancellationToken);

        if (overlappingCount >= TrainerProfile.MaxClientsPerTrainer)
        {
            return Problem(
                detail: $"This trainer is full ({overlappingCount}/{TrainerProfile.MaxClientsPerTrainer} overlapping clients). Please choose another trainer.",
                statusCode: StatusCodes.Status409Conflict);
        }

        var next = new TrainerAssignment
        {
            CustomerRecordId = customer.Id,
            TrainerProfileId = newTrainer.Id,
            StartDate = nextStartDate,
            PeriodEndDate = current.PeriodEndDate,
            EndDate = null,
            AssignedByUserId = actorId,
            CreatedAtUtc = DateTime.UtcNow,
            Note = note
        };

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            current.EndDate = today;
            await dbContext.SaveChangesAsync(cancellationToken);

            dbContext.TrainerAssignments.Add(next);
            dbContext.StaffAuditLogs.Add(BuildAuditLog(
                actorId,
                customer,
                "TrainerChanged",
                $"Changed trainer from {oldTrainerName} to {newTrainer.FullName}."));
            await dbContext.SaveChangesAsync(cancellationToken);

            var nowUtc = DateTime.UtcNow;
            dbContext.TrainerNotifications.Add(new TrainerNotification
            {
                TrainerProfileId = current.TrainerProfileId,
                CustomerRecordId = customer.Id,
                TrainerAssignmentId = current.Id,
                Type = TrainerNotification.TypeClientChanged,
                Title = "Client changed trainer",
                Message = $"{customer.FullName} was moved to another trainer ({newTrainer.FullName}).",
                IsRead = false,
                CreatedAtUtc = nowUtc
            });
            dbContext.TrainerNotifications.Add(new TrainerNotification
            {
                TrainerProfileId = newTrainer.Id,
                CustomerRecordId = customer.Id,
                TrainerAssignmentId = next.Id,
                Type = TrainerNotification.TypeClientAssigned,
                Title = "New client assigned",
                Message = next.PeriodEndDate.HasValue
                    ? $"{customer.FullName} was assigned to you from {next.StartDate:yyyy-MM-dd} to {next.PeriodEndDate:yyyy-MM-dd}."
                    : $"{customer.FullName} was assigned to you starting {next.StartDate:yyyy-MM-dd}.",
                IsRead = false,
                CreatedAtUtc = nowUtc
            });
            await dbContext.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync(cancellationToken);
            return Problem(
                detail: "This customer already has an active trainer. Use Change trainer instead.",
                statusCode: StatusCodes.Status409Conflict);
        }

        return Ok(new ReceptionTrainerAssignmentDto(
            next.Id,
            customer.Id,
            customer.FullName,
            newTrainer.Id,
            newTrainer.FullName,
            newTrainer.Certification,
            newTrainer.IsActive,
            next.StartDate,
            next.EndDate,
            next.Note,
            next.PeriodEndDate));
    }

    [Authorize(Roles = Roles.Receptionist)]
    [HttpPost("customers/{customerId:int}/trainer/end")]
    public async Task<IActionResult> EndTrainer(
        int customerId,
        CancellationToken cancellationToken)
    {
        var actorId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(actorId))
        {
            return Unauthorized();
        }

        var customer = await dbContext.CustomerRecords
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == customerId, cancellationToken);
        if (customer is null)
        {
            return Problem(detail: "Customer not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var current = await dbContext.TrainerAssignments
            .FirstOrDefaultAsync(a => a.CustomerRecordId == customerId && a.EndDate == null, cancellationToken);
        if (current is null)
        {
            return Problem(
                detail: "This customer does not have an active trainer.",
                statusCode: StatusCodes.Status404NotFound);
        }

        var trainerName = await (
            from t in dbContext.TrainerProfiles.AsNoTracking()
            join u in dbContext.Users.AsNoTracking() on t.UserId equals u.Id
            where t.Id == current.TrainerProfileId
            select u.FullName ?? string.Empty)
            .FirstOrDefaultAsync(cancellationToken) ?? "Unknown trainer";

        current.EndDate = GymToday();
        dbContext.StaffAuditLogs.Add(BuildAuditLog(
            actorId,
            customer,
            "TrainerEnded",
            $"Ended assignment with trainer {trainerName}."));
        dbContext.TrainerNotifications.Add(new TrainerNotification
        {
            TrainerProfileId = current.TrainerProfileId,
            CustomerRecordId = customer.Id,
            TrainerAssignmentId = current.Id,
            Type = TrainerNotification.TypeClientRemoved,
            Title = "Client removed",
            Message = $"{customer.FullName} is no longer assigned to you.",
            IsRead = false,
            CreatedAtUtc = DateTime.UtcNow
        });

        await dbContext.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    private StaffAuditLog BuildAuditLog(
        string actorId,
        CustomerRecord customer,
        string action,
        string details)
    {
        var actorName = User.FindFirstValue(ClaimTypes.Name)
            ?? User.Identity?.Name
            ?? Roles.Receptionist;

        return new StaffAuditLog
        {
            AdminUserId = actorId,
            ActorName = actorName,
            ActorRole = Roles.Receptionist,
            TargetUserId = customer.Id.ToString(),
            TargetUserName = customer.FullName,
            TargetRole = "Customer",
            TargetType = "TrainerAssignment",
            Action = action,
            Details = details,
            CreatedAtUtc = DateTime.UtcNow
        };
    }

    private static string? NormalizeNote(string? note) =>
        string.IsNullOrWhiteSpace(note) ? null : note.Trim();

    private static DateOnly GymToday() => DateOnly.FromDateTime(DateTime.Now);
}

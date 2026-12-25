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
[Route("api/trainer")]
[Authorize(Roles = Roles.Trainer)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class TrainerPortalController(
    FitHubDbContext dbContext,
    UserManager<ApplicationUser> userManager,
    IWebHostEnvironment env) : ControllerBase
{
    private const int RadarWindowDays = 7;
    private const int FollowUpContactedDays = 7;

    [HttpGet("profile")]
    public async Task<ActionResult<TrainerPortalProfileDto>> GetProfile(CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return Unauthorized();
        }

        var profile = await dbContext.TrainerProfiles
            .AsNoTracking()
            .Include(t => t.Shifts)
            .FirstOrDefaultAsync(t => t.UserId == user.Id, cancellationToken);

        if (profile is null)
        {
            return Problem(detail: "Trainer profile not found.", statusCode: StatusCodes.Status404NotFound);
        }

        return Ok(new TrainerPortalProfileDto(
            profile.Id,
            user.FullName ?? string.Empty,
            user.Email ?? string.Empty,
            user.PhoneNumber,
            profile.Certification,
            profile.YearsOfExperience,
            profile.Bio,
            profile.PhotoUrl,
            profile.IsActive,
            profile.Shifts
                .OrderBy(s => s.DayOfWeek)
                .ThenBy(s => s.StartTime)
                .Select(s => new TrainerShiftDto(s.Id, s.DayOfWeek, s.StartTime, s.EndTime))
                .ToList(),
            profile.FitnessPhotoUrl,
            profile.PendingPhotoStatus,
            profile.PendingFitnessPhotoStatus,
            !string.IsNullOrEmpty(profile.PendingPhotoPath),
            !string.IsNullOrEmpty(profile.PendingFitnessPhotoPath)));
    }

    [HttpGet("dashboard")]
    public async Task<ActionResult<TrainerDashboardDto>> GetDashboard(CancellationToken cancellationToken)
    {
        var trainer = await GetCurrentTrainerAsync(cancellationToken);
        if (trainer is null)
        {
            return Problem(detail: "Trainer profile not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var nowUtc = DateTime.UtcNow;
        var today = DiscountOfferService.TodayEthiopia();

        var items = await BuildClientSummariesAsync(trainer.Id, nowUtc, today, includeExpired: false, cancellationToken);

        var assignedClientCount = await dbContext.TrainerAssignments
            .AsNoTracking()
            .Where(a => a.TrainerProfileId == trainer.Id)
            .Where(TrainerAssignmentRules.IsCurrent(today))
            .CountAsync(cancellationToken);

        var upcomingClientCount = await dbContext.TrainerAssignments
            .AsNoTracking()
            .Where(a => a.TrainerProfileId == trainer.Id && a.EndDate == null && a.StartDate > today)
            .CountAsync(cancellationToken);

        var assignedCustomerIds = await dbContext.TrainerAssignments
            .AsNoTracking()
            .Where(a => a.TrainerProfileId == trainer.Id)
            .Where(TrainerAssignmentRules.IsCurrent(today))
            .Select(a => a.CustomerRecordId)
            .ToListAsync(cancellationToken);

        var checkedInToday = await dbContext.CheckIns
            .AsNoTracking()
            .Where(c =>
                c.UndoneAtUtc == null &&
                c.CheckInDate == today &&
                assignedCustomerIds.Contains(c.CustomerRecordId))
            .OrderByDescending(c => c.CheckedInAtUtc)
            .Select(c => new TrainerCheckedInTodayDto(
                c.CustomerRecordId,
                c.CustomerRecord.FullName,
                c.CheckedInAtUtc))
            .ToListAsync(cancellationToken);

        var summary = BuildRadarSummary(items);

        return Ok(new TrainerDashboardDto(
            assignedClientCount,
            upcomingClientCount,
            checkedInToday.Count,
            checkedInToday,
            summary));
    }

    [HttpGet("clients")]
    public async Task<ActionResult<IReadOnlyList<TrainerClientSummaryDto>>> GetClients(
        [FromQuery] string? search,
        CancellationToken cancellationToken)
    {
        var trainer = await GetCurrentTrainerAsync(cancellationToken);
        if (trainer is null)
        {
            return Problem(detail: "Trainer profile not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var nowUtc = DateTime.UtcNow;
        var today = DiscountOfferService.TodayEthiopia();

        var items = await BuildClientSummariesAsync(trainer.Id, nowUtc, today, includeExpired: true, cancellationToken);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            items = items
                .Where(c =>
                    c.FullName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    c.Phone.Contains(term, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        return Ok(items);
    }

    [HttpGet("radar")]
    public async Task<ActionResult<TrainerRadarResponseDto>> GetRadar(CancellationToken cancellationToken)
    {
        var trainer = await GetCurrentTrainerAsync(cancellationToken);
        if (trainer is null)
        {
            return Problem(detail: "Trainer profile not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var nowUtc = DateTime.UtcNow;
        var today = DiscountOfferService.TodayEthiopia();

        var items = await BuildClientSummariesAsync(trainer.Id, nowUtc, today, includeExpired: false, cancellationToken);
        var summary = BuildRadarSummary(items);

        return Ok(new TrainerRadarResponseDto(
            summary,
            items.Where(i => i.RadarStatus == "Frozen").OrderBy(i => i.FrozenReturnDate).ThenBy(i => i.FullName).ToList(),
            items.Where(i => i.RadarStatus == "NeedsAttention").OrderByDescending(i => i.DaysSinceLastCheckIn ?? 0).ThenBy(i => i.FullName).ToList(),
            items.Where(i => i.RadarStatus == "EndingSoon").OrderBy(i => i.DaysLeft ?? int.MaxValue).ThenBy(i => i.FullName).ToList(),
            items.Where(i => i.RadarStatus == "OnTrack").OrderBy(i => i.FullName).ToList()));
    }

    [HttpGet("clients/{customerRecordId:int}")]
    public async Task<ActionResult<TrainerClientDetailDto>> GetClientDetail(
        int customerRecordId,
        CancellationToken cancellationToken)
    {
        var trainer = await GetCurrentTrainerAsync(cancellationToken);
        if (trainer is null)
        {
            return Problem(detail: "Trainer profile not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var today = DiscountOfferService.TodayEthiopia();
        var assignment = await dbContext.TrainerAssignments
            .AsNoTracking()
            .Where(a => a.TrainerProfileId == trainer.Id && a.CustomerRecordId == customerRecordId)
            .Where(TrainerAssignmentRules.IsCurrent(today))
            .FirstOrDefaultAsync(cancellationToken);

        if (assignment is null)
        {
            return Problem(detail: "Client not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var nowUtc = DateTime.UtcNow;

        var summaries = await BuildClientSummariesAsync(
            trainer.Id,
            nowUtc,
            today,
            includeExpired: true,
            cancellationToken,
            customerRecordId);

        var clientSummary = summaries.FirstOrDefault();
        if (clientSummary is null)
        {
            return Problem(detail: "Client not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var checkIns = await dbContext.CheckIns
            .AsNoTracking()
            .Where(c => c.CustomerRecordId == customerRecordId && c.UndoneAtUtc == null)
            .OrderByDescending(c => c.CheckedInAtUtc)
            .Take(100)
            .Select(c => new TrainerClientCheckInDto(
                c.Id,
                c.CheckInDate,
                c.CheckedInAtUtc,
                c.SourceType.ToString(),
                c.Method.ToString(),
                c.IsTrainingSession))
            .ToListAsync(cancellationToken);

        var followUps = await dbContext.TrainerFollowUps
            .AsNoTracking()
            .Where(f => f.TrainerProfileId == trainer.Id && f.CustomerRecordId == customerRecordId)
            .OrderByDescending(f => f.FollowedUpAtUtc)
            .Take(50)
            .Select(f => new TrainerFollowUpDto(f.Id, f.Note, f.FollowedUpAtUtc))
            .ToListAsync(cancellationToken);

        return Ok(new TrainerClientDetailDto(
            clientSummary,
            assignment.StartDate,
            assignment.Note,
            checkIns,
            followUps));
    }

    [HttpPost("clients/{customerRecordId:int}/follow-ups")]
    public async Task<ActionResult<TrainerFollowUpDto>> CreateFollowUp(
        int customerRecordId,
        CreateTrainerFollowUpRequest request,
        CancellationToken cancellationToken)
    {
        var userId = userManager.GetUserId(User);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        var trainer = await GetCurrentTrainerAsync(cancellationToken);
        if (trainer is null)
        {
            return Problem(detail: "Trainer profile not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var today = DiscountOfferService.TodayEthiopia();
        var isAssigned = await dbContext.TrainerAssignments
            .AsNoTracking()
            .Where(a => a.TrainerProfileId == trainer.Id && a.CustomerRecordId == customerRecordId)
            .Where(TrainerAssignmentRules.IsCurrent(today))
            .AnyAsync(cancellationToken);

        if (!isAssigned)
        {
            return Problem(detail: "Client not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var summaries = await BuildClientSummariesAsync(
            trainer.Id,
            DateTime.UtcNow,
            today,
            includeExpired: true,
            cancellationToken,
            customerRecordId);

        var summary = summaries.FirstOrDefault();
        if (summary is null || summary.RadarStatus != "NeedsAttention")
        {
            return Problem(
                detail: "Follow-ups can only be logged when the client needs attention.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var note = request.Note.Trim();
        if (string.IsNullOrWhiteSpace(note))
        {
            return Problem(detail: "Note is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var followUp = new TrainerFollowUp
        {
            TrainerProfileId = trainer.Id,
            CustomerRecordId = customerRecordId,
            Note = note,
            FollowedUpAtUtc = DateTime.UtcNow,
            CreatedByUserId = userId
        };

        dbContext.TrainerFollowUps.Add(followUp);
        await dbContext.SaveChangesAsync(cancellationToken);

        return StatusCode(
            StatusCodes.Status201Created,
            new TrainerFollowUpDto(followUp.Id, followUp.Note, followUp.FollowedUpAtUtc));
    }

    private async Task<TrainerProfile?> GetCurrentTrainerAsync(CancellationToken cancellationToken)
    {
        var userId = userManager.GetUserId(User);
        if (string.IsNullOrEmpty(userId))
        {
            return null;
        }

        return await dbContext.TrainerProfiles
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.UserId == userId, cancellationToken);
    }

    private static TrainerRadarSummaryDto BuildRadarSummary(IReadOnlyList<TrainerClientSummaryDto> items) =>
        new(
            items.Count(i => i.RadarStatus == "Frozen"),
            items.Count(i => i.RadarStatus == "NeedsAttention"),
            items.Count(i => i.RadarStatus == "EndingSoon"),
            items.Count(i => i.RadarStatus == "OnTrack"));

    private async Task<List<TrainerClientSummaryDto>> BuildClientSummariesAsync(
        int trainerProfileId,
        DateTime nowUtc,
        DateOnly today,
        bool includeExpired,
        CancellationToken cancellationToken,
        int? onlyCustomerRecordId = null)
    {
        var windowEnd = today.AddDays(RadarWindowDays);

        var assignmentQuery = dbContext.TrainerAssignments
            .AsNoTracking()
            .Where(a => a.TrainerProfileId == trainerProfileId)
            .Where(TrainerAssignmentRules.IsCurrent(today));

        if (onlyCustomerRecordId.HasValue)
        {
            assignmentQuery = assignmentQuery.Where(a => a.CustomerRecordId == onlyCustomerRecordId.Value);
        }

        var assignments = await assignmentQuery
            .Select(a => new
            {
                a.CustomerRecordId,
                a.StartDate,
                a.PeriodEndDate,
                FullName = a.CustomerRecord.FullName,
                Phone = a.CustomerRecord.Phone
            })
            .OrderBy(a => a.FullName)
            .ToListAsync(cancellationToken);

        if (assignments.Count == 0)
        {
            return [];
        }

        var customerIds = assignments.Select(a => a.CustomerRecordId).ToList();

        var memberships = await dbContext.CustomerMemberships
            .AsNoTracking()
            .Where(m =>
                customerIds.Contains(m.CustomerRecordId) &&
                m.Status != CustomerMembershipStatus.Cancelled)
            .Select(m => new
            {
                m.Id,
                m.CustomerRecordId,
                m.StartDate,
                m.EndDate,
                m.Status
            })
            .ToListAsync(cancellationToken);

        var membershipIds = memberships.Select(m => m.Id).ToList();

        var freezes = await dbContext.MembershipFreezes
            .AsNoTracking()
            .Where(f => membershipIds.Contains(f.CustomerMembershipId))
            .Select(f => new
            {
                f.CustomerMembershipId,
                f.StartDate,
                f.EndDate,
                f.UnfrozenAtUtc
            })
            .ToListAsync(cancellationToken);

        var checkIns = await dbContext.CheckIns
            .AsNoTracking()
            .Where(c => customerIds.Contains(c.CustomerRecordId) && c.UndoneAtUtc == null)
            .GroupBy(c => c.CustomerRecordId)
            .Select(g => new
            {
                CustomerRecordId = g.Key,
                LastCheckInDate = g.Max(c => c.CheckInDate),
                LastCheckInAtUtc = g.Max(c => c.CheckedInAtUtc)
            })
            .ToListAsync(cancellationToken);

        var followUps = await dbContext.TrainerFollowUps
            .AsNoTracking()
            .Where(f => f.TrainerProfileId == trainerProfileId && customerIds.Contains(f.CustomerRecordId))
            .GroupBy(f => f.CustomerRecordId)
            .Select(g => g
                .OrderByDescending(f => f.FollowedUpAtUtc)
                .Select(f => new { f.CustomerRecordId, f.FollowedUpAtUtc, f.Note })
                .First())
            .ToListAsync(cancellationToken);

        var membershipsByCustomer = memberships.ToLookup(m => m.CustomerRecordId);
        var freezesByMembership = freezes.ToLookup(f => f.CustomerMembershipId);
        var checkInByCustomer = checkIns.ToDictionary(c => c.CustomerRecordId);
        var followUpByCustomer = followUps.ToDictionary(f => f.CustomerRecordId);

        var results = new List<TrainerClientSummaryDto>(assignments.Count);

        foreach (var assignment in assignments)
        {
            var customerMemberships = membershipsByCustomer[assignment.CustomerRecordId].ToList();

            var activeMembership = customerMemberships
                .Where(m => m.StartDate <= today && m.EndDate >= today)
                .OrderBy(m => m.EndDate)
                .FirstOrDefault();

            if (activeMembership is null && !includeExpired)
            {
                continue;
            }

            checkInByCustomer.TryGetValue(assignment.CustomerRecordId, out var latestCheckIn);
            followUpByCustomer.TryGetValue(assignment.CustomerRecordId, out var latestFollowUp);

            var contacted = false;
            if (latestFollowUp is not null)
            {
                var withinWindow = latestFollowUp.FollowedUpAtUtc >= nowUtc.AddDays(-FollowUpContactedDays);
                var checkedInAfter = latestCheckIn is not null && latestCheckIn.LastCheckInAtUtc > latestFollowUp.FollowedUpAtUtc;
                contacted = withinWindow && !checkedInAfter;
            }

            if (activeMembership is null)
            {
                var latestMembership = customerMemberships
                    .OrderByDescending(m => m.EndDate)
                    .FirstOrDefault();

                var status = latestMembership is not null && latestMembership.StartDate > today
                    ? "Scheduled"
                    : "Expired";

                var daysSinceCheckIn = latestCheckIn is not null
                    ? today.DayNumber - latestCheckIn.LastCheckInDate.DayNumber
                    : (int?)null;

                results.Add(new TrainerClientSummaryDto(
                    assignment.CustomerRecordId,
                    assignment.FullName,
                    assignment.Phone,
                    status,
                    latestMembership?.EndDate,
                    latestMembership is not null && latestMembership.EndDate >= today
                        ? latestMembership.EndDate.DayNumber - today.DayNumber
                        : 0,
                    status,
                    EndingSoon: false,
                    FrozenReturnDate: null,
                    latestCheckIn?.LastCheckInDate,
                    daysSinceCheckIn,
                    contacted,
                    latestFollowUp?.FollowedUpAtUtc,
                    latestFollowUp?.Note));
                continue;
            }

            var membershipFreezes = freezesByMembership[activeMembership.Id].ToList();
            var activeFreeze = membershipFreezes
                .Where(f => f.UnfrozenAtUtc == null && f.StartDate <= today && f.EndDate > today)
                .OrderByDescending(f => f.EndDate)
                .FirstOrDefault();

            var renewed = customerMemberships.Any(m => m.EndDate > windowEnd);
            var endingSoon = activeMembership.EndDate <= windowEnd && !renewed;
            var daysLeft = activeMembership.EndDate.DayNumber - today.DayNumber;

            var lastUnfrozenDate = membershipFreezes
                .Where(f => f.UnfrozenAtUtc != null)
                .Select(f => DateOnly.FromDateTime(f.UnfrozenAtUtc!.Value))
                .OrderByDescending(d => d)
                .FirstOrDefault();

            var baselineDate = assignment.StartDate > activeMembership.StartDate
                ? assignment.StartDate
                : activeMembership.StartDate;

            if (lastUnfrozenDate != default && lastUnfrozenDate > baselineDate)
            {
                baselineDate = lastUnfrozenDate;
            }

            if (latestCheckIn is not null && latestCheckIn.LastCheckInDate > baselineDate)
            {
                baselineDate = latestCheckIn.LastCheckInDate;
            }

            var daysSinceBaseline = Math.Max(0, today.DayNumber - baselineDate.DayNumber);
            var daysSinceLastCheckIn = latestCheckIn is not null
                ? Math.Max(0, today.DayNumber - latestCheckIn.LastCheckInDate.DayNumber)
                : daysSinceBaseline;

            string radarStatus;
            string membershipStatus;
            if (activeFreeze is not null)
            {
                radarStatus = "Frozen";
                membershipStatus = "Frozen";
            }
            else if (daysSinceBaseline >= RadarWindowDays)
            {
                radarStatus = "NeedsAttention";
                membershipStatus = "Active";
            }
            else if (endingSoon)
            {
                radarStatus = "EndingSoon";
                membershipStatus = "Active";
            }
            else
            {
                radarStatus = "OnTrack";
                membershipStatus = "Active";
            }

            results.Add(new TrainerClientSummaryDto(
                assignment.CustomerRecordId,
                assignment.FullName,
                assignment.Phone,
                membershipStatus,
                activeMembership.EndDate,
                daysLeft,
                radarStatus,
                endingSoon,
                activeFreeze?.EndDate,
                latestCheckIn?.LastCheckInDate,
                daysSinceLastCheckIn,
                contacted,
                latestFollowUp?.FollowedUpAtUtc,
                latestFollowUp?.Note,
                assignment.PeriodEndDate,
                assignment.PeriodEndDate.HasValue
                    ? Math.Max(0, assignment.PeriodEndDate.Value.DayNumber - today.DayNumber)
                    : null,
                activeFreeze?.StartDate));
        }

        return results;
    }

    [HttpGet("notifications/unread-count")]
    public async Task<ActionResult<TrainerNotificationUnreadCountDto>> GetUnreadNotificationCount(
        CancellationToken cancellationToken)
    {
        var trainer = await GetCurrentTrainerAsync(cancellationToken);
        if (trainer is null)
        {
            return Problem(detail: "Trainer profile not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var today = DiscountOfferService.TodayEthiopia();
        await EnsurePeriodEndingSoonNotificationsAsync(trainer.Id, today, cancellationToken);

        var count = await dbContext.TrainerNotifications
            .AsNoTracking()
            .CountAsync(n => n.TrainerProfileId == trainer.Id && !n.IsRead, cancellationToken);

        return Ok(new TrainerNotificationUnreadCountDto(count));
    }

    [HttpGet("notifications")]
    public async Task<ActionResult<IReadOnlyList<TrainerNotificationDto>>> GetNotifications(
        CancellationToken cancellationToken)
    {
        var trainer = await GetCurrentTrainerAsync(cancellationToken);
        if (trainer is null)
        {
            return Problem(detail: "Trainer profile not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var today = DiscountOfferService.TodayEthiopia();
        await EnsurePeriodEndingSoonNotificationsAsync(trainer.Id, today, cancellationToken);

        var accessibleCustomerIds = (await dbContext.TrainerAssignments
            .AsNoTracking()
            .Where(a => a.TrainerProfileId == trainer.Id)
            .Select(a => a.CustomerRecordId)
            .Distinct()
            .ToListAsync(cancellationToken))
            .ToHashSet();

        var items = await dbContext.TrainerNotifications
            .AsNoTracking()
            .Where(n => n.TrainerProfileId == trainer.Id)
            .OrderByDescending(n => n.CreatedAtUtc)
            .ThenByDescending(n => n.Id)
            .Take(100)
            .ToListAsync(cancellationToken);

        var result = items
            .Select(n => new TrainerNotificationDto(
                n.Id,
                n.Type,
                n.Title,
                n.Message,
                n.CustomerRecordId,
                n.CustomerRecordId.HasValue && accessibleCustomerIds.Contains(n.CustomerRecordId.Value),
                n.IsRead,
                DateTime.SpecifyKind(n.CreatedAtUtc, DateTimeKind.Utc),
                n.ReadAtUtc.HasValue ? DateTime.SpecifyKind(n.ReadAtUtc.Value, DateTimeKind.Utc) : null))
            .ToList();

        return Ok(result);
    }

    [HttpPost("notifications/{id:int}/read")]
    public async Task<IActionResult> MarkNotificationRead(
        int id,
        CancellationToken cancellationToken)
    {
        var trainer = await GetCurrentTrainerAsync(cancellationToken);
        if (trainer is null)
        {
            return Problem(detail: "Trainer profile not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var notification = await dbContext.TrainerNotifications
            .FirstOrDefaultAsync(n => n.Id == id && n.TrainerProfileId == trainer.Id, cancellationToken);

        if (notification is null)
        {
            return Problem(detail: "Notification not found.", statusCode: StatusCodes.Status404NotFound);
        }

        if (!notification.IsRead)
        {
            notification.IsRead = true;
            notification.ReadAtUtc = DateTime.UtcNow;
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return NoContent();
    }

    [HttpPost("notifications/read-all")]
    public async Task<IActionResult> MarkAllNotificationsRead(CancellationToken cancellationToken)
    {
        var trainer = await GetCurrentTrainerAsync(cancellationToken);
        if (trainer is null)
        {
            return Problem(detail: "Trainer profile not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var unread = await dbContext.TrainerNotifications
            .Where(n => n.TrainerProfileId == trainer.Id && !n.IsRead)
            .ToListAsync(cancellationToken);

        if (unread.Count > 0)
        {
            var nowUtc = DateTime.UtcNow;
            foreach (var notification in unread)
            {
                notification.IsRead = true;
                notification.ReadAtUtc = nowUtc;
            }
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return NoContent();
    }

    private async Task EnsurePeriodEndingSoonNotificationsAsync(
        int trainerProfileId,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var windowEnd = today.AddDays(RadarWindowDays);

        var endingAssignments = await dbContext.TrainerAssignments
            .AsNoTracking()
            .Where(a => a.TrainerProfileId == trainerProfileId)
            .Where(TrainerAssignmentRules.IsCurrent(today))
            .Where(a => a.PeriodEndDate != null && a.PeriodEndDate >= today && a.PeriodEndDate <= windowEnd)
            .Select(a => new
            {
                a.Id,
                a.CustomerRecordId,
                CustomerName = a.CustomerRecord.FullName,
                PeriodEndDate = a.PeriodEndDate!.Value
            })
            .ToListAsync(cancellationToken);

        if (endingAssignments.Count == 0)
        {
            return;
        }

        var assignmentIds = endingAssignments.Select(a => a.Id).ToList();
        var existingIds = (await dbContext.TrainerNotifications
            .AsNoTracking()
            .Where(n =>
                n.TrainerAssignmentId != null &&
                assignmentIds.Contains(n.TrainerAssignmentId.Value) &&
                n.Type == TrainerNotification.TypePeriodEndingSoon)
            .Select(n => n.TrainerAssignmentId!.Value)
            .ToListAsync(cancellationToken))
            .ToHashSet();

        var nowUtc = DateTime.UtcNow;
        var addedAny = false;
        foreach (var assignment in endingAssignments)
        {
            if (existingIds.Contains(assignment.Id))
            {
                continue;
            }

            var daysLeft = Math.Max(0, assignment.PeriodEndDate.DayNumber - today.DayNumber);
            var whenText = daysLeft == 0 ? "today" : daysLeft == 1 ? "in 1 day" : $"in {daysLeft} days";
            dbContext.TrainerNotifications.Add(new TrainerNotification
            {
                TrainerProfileId = trainerProfileId,
                CustomerRecordId = assignment.CustomerRecordId,
                TrainerAssignmentId = assignment.Id,
                Type = TrainerNotification.TypePeriodEndingSoon,
                Title = "Trainer period ending soon",
                Message = $"{assignment.CustomerName}'s trainer period ends {whenText} ({assignment.PeriodEndDate:yyyy-MM-dd}).",
                IsRead = false,
                CreatedAtUtc = nowUtc
            });
            addedAny = true;
        }

        if (!addedAny)
        {
            return;
        }

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Another concurrent request already inserted one or more PeriodEndingSoon rows.
            dbContext.ChangeTracker.Clear();
        }
    }

    [HttpPost("profile/photo")]
    [RequestSizeLimit(TrainerPhotoStorage.MaxRequestBodyBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = TrainerPhotoStorage.MaxRequestBodyBytes)]
    public async Task<IActionResult> UploadProfilePhoto(
        [FromQuery] string? kind,
        IFormFile? file,
        CancellationToken cancellationToken)
    {
        if (!TrainerPhotoStorage.IsValidKind(kind, out var normalizedKind))
        {
            return Problem(detail: "Invalid photo kind. Use 'profile' or 'fitness'.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (file is null || file.Length == 0)
        {
            return Problem(detail: "Please select an image file.", statusCode: StatusCodes.Status400BadRequest);
        }

        var trainer = await GetCurrentTrainerAsync(cancellationToken);
        if (trainer is null)
        {
            return Problem(detail: "Trainer profile not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var (fileName, error) = await TrainerPhotoStorage.SaveAsync(env, file, cancellationToken);
        if (error is not null || fileName is null)
        {
            return Problem(detail: error ?? "Invalid image file.", statusCode: StatusCodes.Status400BadRequest);
        }

        var tracked = await dbContext.TrainerProfiles.FirstOrDefaultAsync(t => t.Id == trainer.Id, cancellationToken);
        if (tracked is null)
        {
            TrainerPhotoStorage.DeleteIfExists(env, fileName);
            return Problem(detail: "Trainer profile not found.", statusCode: StatusCodes.Status404NotFound);
        }

        string? previousPending;
        if (normalizedKind == TrainerPhotoStorage.KindFitness)
        {
            previousPending = tracked.PendingFitnessPhotoPath;
            tracked.PendingFitnessPhotoPath = fileName;
            tracked.PendingFitnessPhotoStatus = TrainerPhotoStorage.StatusPending;
        }
        else
        {
            previousPending = tracked.PendingPhotoPath;
            tracked.PendingPhotoPath = fileName;
            tracked.PendingPhotoStatus = TrainerPhotoStorage.StatusPending;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        TrainerPhotoStorage.DeleteIfExists(env, previousPending);

        return Ok(new { kind = normalizedKind, status = TrainerPhotoStorage.StatusPending });
    }

    [HttpGet("profile/photo/{kind}/pending")]
    public async Task<IActionResult> GetOwnPendingPhoto(string kind, CancellationToken cancellationToken)
    {
        if (!TrainerPhotoStorage.IsValidKind(kind, out var normalizedKind))
        {
            return NotFound();
        }

        var trainer = await GetCurrentTrainerAsync(cancellationToken);
        if (trainer is null)
        {
            return NotFound();
        }

        var fileName = normalizedKind == TrainerPhotoStorage.KindFitness
            ? trainer.PendingFitnessPhotoPath
            : trainer.PendingPhotoPath;

        var fullPath = TrainerPhotoStorage.ResolveFullPath(env, fileName);
        if (fullPath is null || fileName is null)
        {
            return NotFound();
        }

        return PhysicalFile(fullPath, TrainerPhotoStorage.ContentTypeFromFileName(fileName));
    }

    [HttpDelete("profile/photo")]
    public async Task<IActionResult> RemoveProfilePhoto(
        [FromQuery] string? kind,
        CancellationToken cancellationToken)
    {
        if (!TrainerPhotoStorage.IsValidKind(kind, out var normalizedKind))
        {
            return Problem(detail: "Invalid photo kind. Use 'profile' or 'fitness'.", statusCode: StatusCodes.Status400BadRequest);
        }

        var trainer = await GetCurrentTrainerAsync(cancellationToken);
        if (trainer is null)
        {
            return Problem(detail: "Trainer profile not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var tracked = await dbContext.TrainerProfiles.FirstOrDefaultAsync(t => t.Id == trainer.Id, cancellationToken);
        if (tracked is null)
        {
            return Problem(detail: "Trainer profile not found.", statusCode: StatusCodes.Status404NotFound);
        }

        string? fileToDelete;
        bool cancelledPendingOnly;
        if (normalizedKind == TrainerPhotoStorage.KindFitness)
        {
            if (!string.IsNullOrEmpty(tracked.PendingFitnessPhotoPath))
            {
                fileToDelete = tracked.PendingFitnessPhotoPath;
                tracked.PendingFitnessPhotoPath = null;
                tracked.PendingFitnessPhotoStatus = null;
                cancelledPendingOnly = true;
            }
            else
            {
                fileToDelete = tracked.ApprovedFitnessPhotoPath;
                tracked.ApprovedFitnessPhotoPath = null;
                tracked.FitnessPhotoUrl = null;
                tracked.PendingFitnessPhotoStatus = null;
                cancelledPendingOnly = false;
            }
        }
        else
        {
            if (!string.IsNullOrEmpty(tracked.PendingPhotoPath))
            {
                fileToDelete = tracked.PendingPhotoPath;
                tracked.PendingPhotoPath = null;
                tracked.PendingPhotoStatus = null;
                cancelledPendingOnly = true;
            }
            else
            {
                fileToDelete = tracked.ApprovedPhotoPath;
                tracked.ApprovedPhotoPath = null;
                tracked.PhotoUrl = null;
                tracked.PendingPhotoStatus = null;
                cancelledPendingOnly = false;
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        TrainerPhotoStorage.DeleteIfExists(env, fileToDelete);

        return Ok(new { kind = normalizedKind, cancelledPendingOnly });
    }
}

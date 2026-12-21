using FitHub.Api.Identity;
using FitHub.Application.Reception;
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
    [HttpGet("trainers")]
    public async Task<ActionResult<IReadOnlyList<ReceptionTrainerDto>>> GetTrainers(
        [FromQuery] string? search,
        [FromQuery] bool includeInactive = false,
        [FromQuery] int limit = 50,
        CancellationToken cancellationToken = default)
    {
        var safeLimit = Math.Clamp(limit, 1, 100);
        var trimmedSearch = search?.Trim().ToLowerInvariant();

        var query =
            from t in dbContext.TrainerProfiles.AsNoTracking()
            join u in dbContext.Users.AsNoTracking() on t.UserId equals u.Id
            select new
            {
                t.Id,
                FullName = u.FullName ?? string.Empty,
                t.Certification,
                t.YearsOfExperience,
                t.PhotoUrl,
                IsActive = t.IsActive && u.IsActive,
                u.PhoneNumber,
                Shifts = t.Shifts
                    .OrderBy(s => s.DayOfWeek)
                    .ThenBy(s => s.StartTime)
                    .Select(s => new ReceptionTrainerShiftDto(s.Id, s.DayOfWeek, s.StartTime, s.EndTime))
                    .ToList()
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

        var trainers = await query
            .OrderBy(x => x.FullName)
            .ThenBy(x => x.Id)
            .Take(safeLimit)
            .Select(x => new ReceptionTrainerDto(
                x.Id,
                x.FullName,
                x.Certification,
                x.YearsOfExperience,
                x.PhotoUrl,
                x.IsActive,
                x.PhoneNumber,
                x.Shifts))
            .ToListAsync(cancellationToken);

        return Ok(trainers);
    }
}

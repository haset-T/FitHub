using System.Security.Claims;
using FitHub.Api.Identity;
using FitHub.Application.Admin;
using FitHub.Application.CustomerRecords;
using FitHub.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FitHub.Api.Controllers;

[ApiController]
[Route("api/customer-records")]
public class CustomerRecordsController(
    CustomerRecordService service,
    FitHubDbContext dbContext) : ControllerBase
{
    [Authorize(Roles = Roles.Receptionist)]
    [HttpPost]
    public async Task<ActionResult<CustomerRecordDto>> Create(
        CreateCustomerRecordRequest request,
        CancellationToken cancellationToken)
    {
        var actorId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(actorId))
        {
            return Unauthorized();
        }

        var actorName = User.FindFirstValue(ClaimTypes.Name)
            ?? User.Identity?.Name
            ?? "Receptionist";
        var actor = new AuditActor(actorId, actorName, Roles.Receptionist);

        var result = await service.CreateAsync(request, cancellationToken, actor);

        if (result.Status == CreateCustomerRecordStatus.InvalidPhone)
        {
            return Problem(
                detail: "Please enter a valid Ethiopian phone number (e.g., 09XXXXXXXX, 07XXXXXXXX, or +2519XXXXXXXX).",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (result.Status == CreateCustomerRecordStatus.PhoneTaken)
        {
            return Problem(
                detail: "A customer record with this phone number already exists.",
                statusCode: StatusCodes.Status409Conflict);
        }

        return StatusCode(StatusCodes.Status201Created, result.Customer);
    }

    [Authorize(Roles = Roles.Receptionist)]
    [HttpGet("search")]
    public async Task<ActionResult<IReadOnlyList<CustomerSearchResultDto>>> Search(
        [FromQuery] string? phone,
        [FromQuery] string? name,
        CancellationToken cancellationToken)
    {
        var hasPhone = !string.IsNullOrWhiteSpace(phone);
        var hasName = !string.IsNullOrWhiteSpace(name);

        if (hasPhone && hasName)
        {
            return Problem(
                detail: "Search by phone or by name, not both.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (hasName)
        {
            var trimmedName = name!.Trim();
            if (trimmedName.Length < 1)
            {
                return Problem(
                    detail: "Type at least 1 letter of the name.",
                    statusCode: StatusCodes.Status400BadRequest);
            }

            if (trimmedName.Length > 50)
            {
                return Problem(
                    detail: "Name search must be 50 characters or fewer.",
                    statusCode: StatusCodes.Status400BadRequest);
            }

            var nameResults = await service.SearchByNameAsync(trimmedName, cancellationToken);
            return Ok(await EnrichWithCurrentTrainerAsync(nameResults, cancellationToken));
        }

        var results = await service.SearchByPhoneAsync(phone, cancellationToken);
        if (results is null)
        {
            return Problem(
                detail: "Please enter at least 4 phone digits to search.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        return Ok(await EnrichWithCurrentTrainerAsync(results, cancellationToken));
    }

    private async Task<IReadOnlyList<CustomerSearchResultDto>> EnrichWithCurrentTrainerAsync(
        IReadOnlyList<CustomerSearchResultDto> customers,
        CancellationToken cancellationToken)
    {
        if (customers.Count == 0)
        {
            return customers;
        }

        var ids = customers.Select(c => c.Id).ToList();
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));
        var activeAssignments = await (
            from a in dbContext.TrainerAssignments.AsNoTracking()
            join t in dbContext.TrainerProfiles.AsNoTracking() on a.TrainerProfileId equals t.Id
            join u in dbContext.Users.AsNoTracking() on t.UserId equals u.Id
            where a.EndDate == null
                && (a.PeriodEndDate == null || (a.StartDate <= today && a.PeriodEndDate >= today))
                && ids.Contains(a.CustomerRecordId)
            select new
            {
                a.CustomerRecordId,
                TrainerId = t.Id,
                TrainerName = u.FullName ?? string.Empty,
                TrainerIsActive = t.IsActive && u.IsActive
            })
            .ToDictionaryAsync(x => x.CustomerRecordId, cancellationToken);

        return customers
            .Select(c => activeAssignments.TryGetValue(c.Id, out var a)
                ? c with
                {
                    CurrentTrainerId = a.TrainerId,
                    CurrentTrainerName = a.TrainerName,
                    CurrentTrainerIsActive = a.TrainerIsActive
                }
                : c)
            .ToList();
    }
}

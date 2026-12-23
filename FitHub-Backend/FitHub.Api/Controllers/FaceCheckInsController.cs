using System.Security.Claims;
using System.Text.Json;
using FitHub.Api.Identity;
using FitHub.Application.Admin;
using FitHub.Application.DiscountOffers;
using FitHub.Domain.Entities;
using FitHub.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FitHub.Api.Controllers;

[ApiController]
public class FaceCheckInsController(
    FitHubDbContext dbContext,
    IAuditLogger auditLogger) : ControllerBase
{
    private const int ExpectedDescriptorLength = 128;
    private const string DefaultModelVersion = "faceapi-128";
    private const int MaxModelVersionLength = 64;

    [HttpGet("api/customers/me/face-status")]
    [Authorize(Roles = Roles.Customer)]
    public async Task<ActionResult<CustomerFaceStatusDto>> GetMyFaceStatus(
        CancellationToken cancellationToken = default)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        var customerRecordId = await dbContext.CustomerRecords
            .AsNoTracking()
            .Where(c => c.UserId == userId)
            .Select(c => (int?)c.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (customerRecordId is null)
        {
            return Ok(new CustomerFaceStatusDto(false, false));
        }

        var today = DiscountOfferService.TodayEthiopia();

        var hasFaceRegistered = await dbContext.CustomerFaceDescriptors
            .AsNoTracking()
            .AnyAsync(f => f.CustomerRecordId == customerRecordId.Value, cancellationToken);

        var hasActiveMembership = await dbContext.CustomerMemberships
            .AsNoTracking()
            .AnyAsync(m => m.CustomerRecordId == customerRecordId.Value
                && m.Status == CustomerMembershipStatus.Active
                && m.StartDate <= today
                && m.EndDate >= today, cancellationToken);

        return Ok(new CustomerFaceStatusDto(hasFaceRegistered, hasActiveMembership));
    }

    [HttpGet("api/reception/face-descriptors")]
    [Authorize(Roles = Roles.Receptionist)]
    public async Task<ActionResult<IReadOnlyList<FaceDescriptorItemDto>>> GetAll(
        CancellationToken cancellationToken = default)
    {
        var today = DiscountOfferService.TodayEthiopia();

        var activeMembershipCustomerIds = dbContext.CustomerMemberships
            .AsNoTracking()
            .Where(m => m.Status == CustomerMembershipStatus.Active
                && m.StartDate <= today
                && m.EndDate >= today)
            .Select(m => m.CustomerRecordId);

        var dailyPassCustomerIds = dbContext.DailyPasses
            .AsNoTracking()
            .Where(d => d.PassDate == today)
            .Select(d => d.CustomerRecordId);

        var rows = await (
            from f in dbContext.CustomerFaceDescriptors.AsNoTracking()
            join c in dbContext.CustomerRecords.AsNoTracking() on f.CustomerRecordId equals c.Id
            where activeMembershipCustomerIds.Contains(f.CustomerRecordId)
                || dailyPassCustomerIds.Contains(f.CustomerRecordId)
            orderby c.FullName
            select new
            {
                f.CustomerRecordId,
                c.FullName,
                c.Phone,
                f.DescriptorJson,
                f.ModelVersion,
                f.RegisteredAtUtc,
                f.UpdatedAtUtc
            }
        ).ToListAsync(cancellationToken);

        var result = new List<FaceDescriptorItemDto>(rows.Count);
        foreach (var row in rows)
        {
            var descriptor = DeserializeDescriptor(row.DescriptorJson);
            if (descriptor is null)
            {
                continue;
            }

            result.Add(new FaceDescriptorItemDto(
                row.CustomerRecordId,
                row.FullName,
                row.Phone,
                descriptor,
                row.ModelVersion,
                row.RegisteredAtUtc,
                row.UpdatedAtUtc));
        }

        return Ok(result);
    }

    [HttpPut("api/reception/customers/{customerRecordId:int}/face-descriptor")]
    [Authorize(Roles = Roles.Receptionist)]
    public async Task<ActionResult<SaveFaceDescriptorResponseDto>> Save(
        int customerRecordId,
        [FromBody] SaveFaceDescriptorRequest? request,
        CancellationToken cancellationToken = default)
    {
        if (request?.Descriptor is null || request.Descriptor.Length == 0)
        {
            return BadRequest(new { message = "Face descriptor is required." });
        }

        if (request.Descriptor.Length != ExpectedDescriptorLength)
        {
            return BadRequest(new { message = $"Face descriptor must contain exactly {ExpectedDescriptorLength} values." });
        }

        if (request.Descriptor.Any(v => !float.IsFinite(v)))
        {
            return BadRequest(new { message = "Face descriptor contains invalid numeric values." });
        }

        var modelVersion = string.IsNullOrWhiteSpace(request.ModelVersion)
            ? DefaultModelVersion
            : request.ModelVersion.Trim();

        if (modelVersion.Length > MaxModelVersionLength)
        {
            return BadRequest(new { message = $"Model version must be at most {MaxModelVersionLength} characters." });
        }

        var customer = await dbContext.CustomerRecords
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == customerRecordId, cancellationToken);

        if (customer is null)
        {
            return NotFound(new { message = "Customer not found." });
        }

        var actor = GetAuditActor();
        var nowUtc = DateTime.UtcNow;
        var descriptorJson = JsonSerializer.Serialize(request.Descriptor);

        var existing = await dbContext.CustomerFaceDescriptors
            .FirstOrDefaultAsync(f => f.CustomerRecordId == customerRecordId, cancellationToken);

        bool isUpdate;
        if (existing is null)
        {
            existing = new CustomerFaceDescriptor
            {
                CustomerRecordId = customerRecordId,
                DescriptorJson = descriptorJson,
                ModelVersion = modelVersion,
                RegisteredAtUtc = nowUtc,
                RegisteredByUserId = actor.UserId
            };
            dbContext.CustomerFaceDescriptors.Add(existing);
            isUpdate = false;
        }
        else
        {
            existing.DescriptorJson = descriptorJson;
            existing.ModelVersion = modelVersion;
            existing.RegisteredByUserId = actor.UserId;
            existing.UpdatedAtUtc = nowUtc;
            isUpdate = true;
        }

        auditLogger.Add(
            actor,
            isUpdate ? "FaceDescriptor.Updated" : "FaceDescriptor.Registered",
            "CustomerFaceDescriptor",
            customerRecordId.ToString(),
            customer.FullName,
            Roles.Customer,
            $"Model: {modelVersion}, Length: {request.Descriptor.Length}");

        await dbContext.SaveChangesAsync(cancellationToken);

        return Ok(new SaveFaceDescriptorResponseDto(
            existing.CustomerRecordId,
            existing.ModelVersion,
            existing.RegisteredAtUtc,
            existing.UpdatedAtUtc,
            isUpdate));
    }

    [HttpDelete("api/reception/customers/{customerRecordId:int}/face-descriptor")]
    [Authorize(Roles = Roles.Receptionist)]
    public async Task<IActionResult> Delete(
        int customerRecordId,
        CancellationToken cancellationToken = default)
    {
        var existing = await dbContext.CustomerFaceDescriptors
            .Include(f => f.CustomerRecord)
            .FirstOrDefaultAsync(f => f.CustomerRecordId == customerRecordId, cancellationToken);

        if (existing is null)
        {
            return NotFound(new { message = "No face descriptor is registered for this customer." });
        }

        var actor = GetAuditActor();
        dbContext.CustomerFaceDescriptors.Remove(existing);

        auditLogger.Add(
            actor,
            "FaceDescriptor.Deleted",
            "CustomerFaceDescriptor",
            customerRecordId.ToString(),
            existing.CustomerRecord.FullName,
            Roles.Customer,
            "Face descriptor removed.");

        await dbContext.SaveChangesAsync(cancellationToken);

        return NoContent();
    }

    private static float[]? DeserializeDescriptor(string json)
    {
        try
        {
            var values = JsonSerializer.Deserialize<float[]>(json);
            if (values is null || values.Length != ExpectedDescriptorLength || values.Any(v => !float.IsFinite(v)))
            {
                return null;
            }
            return values;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private AuditActor GetAuditActor()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        var name = User.FindFirstValue(ClaimTypes.Name)
            ?? User.FindFirstValue("name")
            ?? User.FindFirstValue(ClaimTypes.Email)
            ?? "Receptionist";
        var role = User.IsInRole(Roles.Admin) ? Roles.Admin : Roles.Receptionist;
        return new AuditActor(userId, name, role);
    }
}

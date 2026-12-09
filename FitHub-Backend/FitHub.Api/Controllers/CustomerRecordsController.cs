using FitHub.Api.Identity;
using FitHub.Application.CustomerRecords;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitHub.Api.Controllers;

[ApiController]
[Route("api/customer-records")]
public class CustomerRecordsController(CustomerRecordService service) : ControllerBase
{
    [Authorize(Roles = Roles.Receptionist)]
    [HttpPost]
    public async Task<ActionResult<CustomerRecordDto>> Create(
        CreateCustomerRecordRequest request,
        CancellationToken cancellationToken)
    {
        var result = await service.CreateAsync(request, cancellationToken);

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
        CancellationToken cancellationToken)
    {
        var results = await service.SearchByPhoneAsync(phone, cancellationToken);
        if (results is null)
        {
            return Problem(
                detail: "Please enter at least 4 phone digits to search.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        return Ok(results);
    }
}

using FitHub.Api.Identity;
using FitHub.Application.Events;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace FitHub.Api.Controllers;

[ApiController]
[Route("api/events")]
public class EventsController(EventService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<EventDto>>> GetPublic(CancellationToken cancellationToken)
    {
        return Ok(await service.GetPublicAsync(cancellationToken));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<EventDto>> GetPublicById(int id, CancellationToken cancellationToken)
    {
        var ev = await service.GetPublicByIdAsync(id, cancellationToken);
        return ev is null ? EventNotFound() : Ok(ev);
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpGet("all")]
    public async Task<ActionResult<List<AdminEventDto>>> GetAll(CancellationToken cancellationToken)
    {
        return Ok(await service.GetAllAsync(cancellationToken));
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPost]
    public async Task<ActionResult<AdminEventDto>> Create(
        SaveEventRequest? request,
        CancellationToken cancellationToken)
    {
        if (request is null)
        {
            return Problem(
                detail: "The form data is not valid. Please check the dates and times.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var result = await service.CreateAsync(request, cancellationToken);
        if (result.Status == EventActionStatus.InvalidInput)
        {
            return ValidationProblemResponse(result.ValidationErrors!);
        }

        return StatusCode(StatusCodes.Status201Created, result.Value);
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<AdminEventDto>> Update(
        int id,
        SaveEventRequest? request,
        CancellationToken cancellationToken)
    {
        if (request is null)
        {
            return Problem(
                detail: "The form data is not valid. Please check the dates and times.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var result = await service.UpdateAsync(id, request, cancellationToken);
        return result.Status switch
        {
            EventActionStatus.NotFound => EventNotFound(),
            EventActionStatus.Conflict => Problem(detail: result.ErrorMessage, statusCode: StatusCodes.Status409Conflict),
            EventActionStatus.InvalidInput => ValidationProblemResponse(result.ValidationErrors!),
            _ => Ok(result.Value)
        };
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPatch("{id:int}/cancel")]
    public async Task<ActionResult<AdminEventDto>> Cancel(int id, CancellationToken cancellationToken)
    {
        var result = await service.CancelAsync(id, cancellationToken);
        return result.Status switch
        {
            EventActionStatus.NotFound => EventNotFound(),
            EventActionStatus.Conflict => Problem(detail: result.ErrorMessage, statusCode: StatusCodes.Status409Conflict),
            _ => Ok(result.Value)
        };
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var result = await service.DeleteAsync(id, cancellationToken);
        return result.Status switch
        {
            EventActionStatus.NotFound => EventNotFound(),
            EventActionStatus.Conflict => Problem(detail: result.ErrorMessage, statusCode: StatusCodes.Status409Conflict),
            _ => NoContent()
        };
    }

    private ActionResult ValidationProblemResponse(Dictionary<string, string[]> errors)
    {
        var modelState = new ModelStateDictionary();
        foreach (var kv in errors)
        {
            foreach (var msg in kv.Value)
            {
                modelState.AddModelError(kv.Key, msg);
            }
        }
        return ValidationProblem(modelState);
    }

    private ObjectResult EventNotFound() =>
        Problem(detail: "Event not found.", statusCode: StatusCodes.Status404NotFound);
}

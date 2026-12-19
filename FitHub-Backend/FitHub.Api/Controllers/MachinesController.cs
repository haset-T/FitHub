using FitHub.Api.Identity;
using FitHub.Application.Machines;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitHub.Api.Controllers;

[ApiController]
[Route("api/machines")]
public class MachinesController(MachineService service) : ControllerBase
{
    private const long UploadBodyLimitBytes = 31_457_280; // 30 MB

    [HttpGet]
    public async Task<ActionResult<List<MachineDto>>> GetActive(CancellationToken cancellationToken)
    {
        return Ok(await service.GetActiveAsync(cancellationToken));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<MachineDto>> GetActiveById(int id, CancellationToken cancellationToken)
    {
        var machine = await service.GetActiveByIdAsync(id, cancellationToken);
        if (machine is null)
        {
            return MachineNotFound();
        }

        return Ok(machine);
    }

    [HttpGet("{id:int}/video")]
    public async Task<IActionResult> StreamActiveVideo(int id, CancellationToken cancellationToken)
    {
        var info = await service.GetVideoStreamInfoAsync(id, activeOnly: true, cancellationToken);
        return ServeVideoFile(info);
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpGet("{id:int}/video/preview")]
    public async Task<IActionResult> StreamAdminVideoPreview(int id, CancellationToken cancellationToken)
    {
        var info = await service.GetVideoStreamInfoAsync(id, activeOnly: false, cancellationToken);
        return ServeVideoFile(info);
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpGet("all")]
    public async Task<ActionResult<List<AdminMachineDto>>> GetAll(CancellationToken cancellationToken)
    {
        return Ok(await service.GetAllAsync(cancellationToken));
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPost]
    public async Task<ActionResult<AdminMachineDto>> Create(
        SaveMachineRequest request,
        CancellationToken cancellationToken)
    {
        var result = await service.CreateAsync(request, cancellationToken);
        return result.Status switch
        {
            MachineActionStatus.NameTaken => Problem(detail: result.ErrorMessage, statusCode: StatusCodes.Status409Conflict),
            MachineActionStatus.InvalidInput => Problem(detail: result.ErrorMessage, statusCode: StatusCodes.Status400BadRequest),
            _ => StatusCode(StatusCodes.Status201Created, result.Value)
        };
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<AdminMachineDto>> Update(
        int id,
        SaveMachineRequest request,
        CancellationToken cancellationToken)
    {
        var result = await service.UpdateAsync(id, request, cancellationToken);
        return result.Status switch
        {
            MachineActionStatus.NotFound => MachineNotFound(),
            MachineActionStatus.NameTaken => Problem(detail: result.ErrorMessage, statusCode: StatusCodes.Status409Conflict),
            MachineActionStatus.InvalidInput => Problem(detail: result.ErrorMessage, statusCode: StatusCodes.Status400BadRequest),
            _ => Ok(result.Value)
        };
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPatch("{id:int}/deactivate")]
    public async Task<ActionResult<AdminMachineDto>> Deactivate(int id, CancellationToken cancellationToken)
    {
        var result = await service.SetActiveAsync(id, false, cancellationToken);
        return result.Status == MachineActionStatus.NotFound ? MachineNotFound() : Ok(result.Value);
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPatch("{id:int}/reactivate")]
    public async Task<ActionResult<AdminMachineDto>> Reactivate(int id, CancellationToken cancellationToken)
    {
        var result = await service.SetActiveAsync(id, true, cancellationToken);
        return result.Status == MachineActionStatus.NotFound ? MachineNotFound() : Ok(result.Value);
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPost("{id:int}/video")]
    [RequestSizeLimit(UploadBodyLimitBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = UploadBodyLimitBytes)]
    public async Task<ActionResult<AdminMachineDto>> UploadVideo(
        int id,
        IFormFile? file,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            return Problem(detail: "Please select an MP4 video file.", statusCode: StatusCodes.Status400BadRequest);
        }

        await using var stream = file.OpenReadStream();
        var result = await service.UploadVideoAsync(
            id,
            stream,
            file.FileName,
            file.ContentType,
            cancellationToken);

        return result.Status switch
        {
            MachineActionStatus.NotFound => MachineNotFound(),
            MachineActionStatus.PayloadTooLarge => Problem(detail: result.ErrorMessage, statusCode: StatusCodes.Status413PayloadTooLarge),
            MachineActionStatus.InvalidInput => Problem(detail: result.ErrorMessage, statusCode: StatusCodes.Status400BadRequest),
            _ => Ok(result.Value)
        };
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpDelete("{id:int}/video")]
    public async Task<ActionResult<AdminMachineDto>> RemoveVideo(int id, CancellationToken cancellationToken)
    {
        var result = await service.RemoveVideoAsync(id, cancellationToken);
        return result.Status == MachineActionStatus.NotFound ? MachineNotFound() : Ok(result.Value);
    }

    private IActionResult ServeVideoFile(VideoStreamInfo? info)
    {
        if (info is null)
        {
            return NotFound();
        }

        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.ContentDisposition = "inline";
        Response.Headers.CacheControl = "no-cache";

        return PhysicalFile(info.FullPath, info.ContentType, enableRangeProcessing: true);
    }

    private ObjectResult MachineNotFound() =>
        Problem(detail: "Machine not found.", statusCode: StatusCodes.Status404NotFound);
}

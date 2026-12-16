using System.Security.Claims;
using FitHub.Api.Identity;
using FitHub.Application.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitHub.Api.Controllers;

[ApiController]
[Route("api/payments")]
[Authorize(Roles = Roles.Customer)]
public class PaymentsController(
    OnlinePaymentService service,
    IConfiguration configuration) : ControllerBase
{
    [HttpPost("chapa/initialize")]
    public async Task<ActionResult<InitializeOnlinePaymentResponse>> Initialize(
        InitializeOnlinePaymentRequest request,
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        var userEmail = User.FindFirstValue(ClaimTypes.Email);
        var frontendBaseUrl = configuration["Frontend:BaseUrl"] ?? "http://localhost:4200";

        var result = await service.InitializeAsync(
            request,
            userId,
            userEmail,
            frontendBaseUrl,
            cancellationToken);

        return result.Status switch
        {
            InitializePaymentStatus.Success => Ok(result.Response),
            InitializePaymentStatus.CustomerRecordNotFound => Problem(
                detail: result.ErrorMessage,
                statusCode: StatusCodes.Status404NotFound),
            InitializePaymentStatus.PackageNotFound => Problem(
                detail: result.ErrorMessage,
                statusCode: StatusCodes.Status404NotFound),
            InitializePaymentStatus.OverlappingMembership or
            InitializePaymentStatus.DuplicateDailyPass => Problem(
                detail: result.ErrorMessage,
                statusCode: StatusCodes.Status409Conflict),
            InitializePaymentStatus.DailyPassUnavailable or
            InitializePaymentStatus.ChapaError => Problem(
                detail: result.ErrorMessage,
                statusCode: StatusCodes.Status503ServiceUnavailable),
            _ => Problem(
                detail: result.ErrorMessage,
                statusCode: StatusCodes.Status400BadRequest)
        };
    }

    [HttpPost("chapa/verify")]
    public async Task<ActionResult<VerifyOnlinePaymentResponse>> Verify(
        VerifyOnlinePaymentRequest request,
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        var result = await service.VerifyAsync(request.TxRef, userId, cancellationToken);
        if (result is null)
        {
            return Problem(
                detail: "Payment not found.",
                statusCode: StatusCodes.Status404NotFound);
        }

        return Ok(result);
    }
}

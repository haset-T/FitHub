using FitHub.Api.Identity;
using FitHub.Application.CustomerRecords;
using FitHub.Domain.Entities;
using FitHub.Persistence;
using FitHub.Persistence.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Antiforgery;


namespace FitHub.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager) : ControllerBase
{

    [HttpGet("csrf")]
    public IActionResult Csrf(
    [FromServices] IAntiforgery antiforgery,
    [FromServices] IWebHostEnvironment environment)
    {
        var tokens = antiforgery.GetAndStoreTokens(HttpContext);

        // Angular must be able to read this one, so it isn't HttpOnly
        Response.Cookies.Append("XSRF-TOKEN", tokens.RequestToken!, new CookieOptions
        {
            HttpOnly = false,
            SameSite = SameSiteMode.Lax,
            Secure = !environment.IsDevelopment() || Request.IsHttps
        });

        return NoContent();
    }

    [HttpPost("register")]
    public async Task<ActionResult<CurrentUserDto>> Register(
        RegisterRequest request,
        [FromServices] RoleManager<IdentityRole> roleManager,
        [FromServices] ICustomerRecordRepository customerRecordRepository,
        [FromServices] FitHubDbContext dbContext,
        CancellationToken cancellationToken)
    {
        var normalizedPhone = CustomerRecordService.NormalizeEthiopianPhone(request.Phone);
        if (normalizedPhone is null)
        {
            return Problem(
                detail: "Please enter a valid Ethiopian phone number (e.g., 09XXXXXXXX, 07XXXXXXXX, or +2519XXXXXXXX).",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (await customerRecordRepository.PhoneExistsAsync(normalizedPhone, cancellationToken))
        {
            return Problem(
                detail: "A customer record with this phone number already exists.",
                statusCode: StatusCodes.Status409Conflict);
        }

        var userName = request.UserName.Trim();
        if (await userManager.FindByNameAsync(userName) is not null)
        {
            return Problem(
                detail: "This username is already taken.",
                statusCode: StatusCodes.Status409Conflict);
        }

        if (!await roleManager.RoleExistsAsync(Roles.Customer))
        {
            await roleManager.CreateAsync(new IdentityRole(Roles.Customer));
        }

        var email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim();
        var user = new ApplicationUser
        {
            UserName = userName,
            Email = email
        };

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var createResult = await userManager.CreateAsync(user, request.Password);
        if (!createResult.Succeeded)
        {
            await transaction.RollbackAsync(cancellationToken);

            if (createResult.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.DuplicateUserName)))
            {
                return Problem(
                    detail: "This username is already taken.",
                    statusCode: StatusCodes.Status409Conflict);
            }

            return Problem(
                detail: string.Join(" ", createResult.Errors.Select(e => e.Description)),
                statusCode: StatusCodes.Status400BadRequest);
        }

        var roleResult = await userManager.AddToRoleAsync(user, Roles.Customer);
        if (!roleResult.Succeeded)
        {
            await transaction.RollbackAsync(cancellationToken);
            return Problem(
                detail: "Could not assign customer role.",
                statusCode: StatusCodes.Status500InternalServerError);
        }

        var customer = new CustomerRecord
        {
            FullName = request.FullName.Trim(),
            Phone = normalizedPhone,
            Email = email,
            UserId = user.Id
        };

        if (!await customerRecordRepository.AddAsync(customer, cancellationToken))
        {
            await transaction.RollbackAsync(cancellationToken);
            return Problem(
                detail: "A customer record with this phone number already exists.",
                statusCode: StatusCodes.Status409Conflict);
        }

        await transaction.CommitAsync(cancellationToken);

        return StatusCode(StatusCodes.Status201Created, await ToDtoAsync(user));
    }

    [HttpPost("login")]
    public async Task<ActionResult<CurrentUserDto>> Login(LoginRequest request)
    {
        var result = await signInManager.PasswordSignInAsync(
            request.UserName,
            request.Password,
            isPersistent: false,
            lockoutOnFailure: true);

        if (!result.Succeeded)
        {
            // The same message for every failure, so we don't reveal which part was wrong
            return Problem(
                detail: "We couldn't log you in. Check your details, or try again in a few minutes.",
                statusCode: StatusCodes.Status401Unauthorized);
        }

        var user = await userManager.FindByNameAsync(request.UserName);

        return Ok(await ToDtoAsync(user!));
    }

    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await signInManager.SignOutAsync();

        return NoContent();
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<ActionResult<CurrentUserDto>> Me()
    {
        var user = await userManager.GetUserAsync(User);

        if (user is null)
        {
            return Unauthorized();
        }

        return Ok(await ToDtoAsync(user));
    }

    private async Task<CurrentUserDto> ToDtoAsync(ApplicationUser user)
    {
        return new CurrentUserDto(user.UserName!, await userManager.GetRolesAsync(user));
    }
}
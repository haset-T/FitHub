using FitHub.Api.Identity;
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
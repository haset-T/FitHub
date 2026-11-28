using System.ComponentModel.DataAnnotations;

namespace FitHub.Api.Identity;

// What the user sends to log in
public record LoginRequest(
    [Required(ErrorMessage = "Please enter your username.")] string UserName,
    [Required(ErrorMessage = "Please enter your password.")] string Password);

// What we send back. It never includes the password or its hash.
public record CurrentUserDto(string UserName, IList<string> Roles);
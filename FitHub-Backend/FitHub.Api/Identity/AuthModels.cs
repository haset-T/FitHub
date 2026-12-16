using System.ComponentModel.DataAnnotations;

namespace FitHub.Api.Identity;

// What the user sends to log in (email or username)
public record LoginRequest(
    [Required(ErrorMessage = "Please enter your email or username.")] string UserName,
    [Required(ErrorMessage = "Please enter your password.")] string Password);

public record ForgotPasswordRequest(
    [Required(ErrorMessage = "Please enter your email address.")]
    [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
    string Email);

public record ResetPasswordRequest(
    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
    string Email,
    [Required(ErrorMessage = "Reset token is required.")]
    string Token,
    [Required(ErrorMessage = "Please enter a new password.")]
    string NewPassword);

public record ChangePasswordRequest(
    [Required(ErrorMessage = "Please enter your current password.")]
    string CurrentPassword,
    [Required(ErrorMessage = "Please enter a new password.")]
    string NewPassword);

// What we send back. It never includes the password or its hash.
public record CurrentUserDto(string UserName, IList<string> Roles, bool MustChangePassword = false);
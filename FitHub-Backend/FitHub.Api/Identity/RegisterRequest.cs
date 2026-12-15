using System.ComponentModel.DataAnnotations;

namespace FitHub.Api.Identity;

public record RegisterRequest(
    [Required(ErrorMessage = "Please enter a username.")]
    [StringLength(50, ErrorMessage = "Username can be at most 50 characters.")]
    [RegularExpression(@"^[^@]+$", ErrorMessage = "Username cannot contain '@'.")]
    string UserName,

    [Required(ErrorMessage = "Please enter a password.")]
    string Password,

    [Required(ErrorMessage = "Please enter your full name.")]
    [StringLength(100, ErrorMessage = "Full name can be at most 100 characters.")]
    string FullName,

    [Required(ErrorMessage = "Please enter a phone number.")]
    [StringLength(30, ErrorMessage = "Phone number can be at most 30 characters.")]
    string Phone,

    [Required(ErrorMessage = "Please enter your email address.")]
    [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
    [StringLength(256, ErrorMessage = "Email can be at most 256 characters.")]
    string Email);

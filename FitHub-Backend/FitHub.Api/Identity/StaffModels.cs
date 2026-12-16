using System.ComponentModel.DataAnnotations;

namespace FitHub.Api.Identity;

public record CreateStaffRequest(
    [Required(ErrorMessage = "Username is required.")] string UserName,
    [Required(ErrorMessage = "Full name is required.")] string FullName,
    [Required(ErrorMessage = "Phone number is required.")] string Phone,
    [Required(ErrorMessage = "Temporary password is required.")] string TemporaryPassword,
    [Required(ErrorMessage = "Role is required.")] string Role);

public record StaffDto(
    string Id,
    string UserName,
    string FullName,
    string Phone,
    string Role,
    bool IsActive,
    bool MustChangePassword);

public record ResetStaffPasswordResponse(
    string Id,
    string UserName,
    string TemporaryPassword);

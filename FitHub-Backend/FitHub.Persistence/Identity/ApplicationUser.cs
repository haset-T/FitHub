using Microsoft.AspNetCore.Identity;

namespace FitHub.Persistence.Identity;

// A login account for FitHub
public class ApplicationUser : IdentityUser
{
    public string? FullName { get; set; }
    public bool IsActive { get; set; } = true;
    public bool MustChangePassword { get; set; }
}
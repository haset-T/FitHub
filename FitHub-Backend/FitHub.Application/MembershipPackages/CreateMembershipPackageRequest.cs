using System.ComponentModel.DataAnnotations;

namespace FitHub.Application.MembershipPackages;

public record CreateMembershipPackageRequest(
    [Required(ErrorMessage = "Please enter a package name.")]
    [StringLength(100, ErrorMessage = "The package name can be at most 100 characters.")]
    string Name,

    [Range(1, 24, ErrorMessage = "Duration must be from 1 to 24 months.")]
    int DurationInMonths,

    [Range(typeof(decimal), "0.01", "1000000",
        ParseLimitsInInvariantCulture = true,
        ErrorMessage = "Price must be from 0.01 to 1,000,000.")]
    decimal Price,

    [Range(0, 180, ErrorMessage = "Freeze days must be from 0 to 180.")]
    int FreezeDaysAllowed = 0);
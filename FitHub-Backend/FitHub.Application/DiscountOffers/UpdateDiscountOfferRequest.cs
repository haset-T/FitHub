using System.ComponentModel.DataAnnotations;

namespace FitHub.Application.DiscountOffers;

public record UpdateDiscountOfferRequest(
    [Required(ErrorMessage = "Please enter an offer name.")]
    [StringLength(100, ErrorMessage = "The offer name can be at most 100 characters.")]
    string Name,

    [Required(ErrorMessage = "Please choose a start date.")]
    DateOnly? StartDate,

    [Required(ErrorMessage = "Please choose an end date.")]
    DateOnly? EndDate,

    [Required(ErrorMessage = "Please select at least one package.")]
    [MinLength(1, ErrorMessage = "Please select at least one package.")]
    List<DiscountOfferPackageRequest> Packages);

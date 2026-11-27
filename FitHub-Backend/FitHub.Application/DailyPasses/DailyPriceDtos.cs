using System.ComponentModel.DataAnnotations;

namespace FitHub.Application.DailyPasses;

public record DailyPriceDto(decimal Price);

public record SetDailyPriceRequest(
    [Range(typeof(decimal), "0.01", "1000000",
        ParseLimitsInInvariantCulture = true,
        ErrorMessage = "Price must be from 0.01 to 1,000,000.")]
    decimal Price);
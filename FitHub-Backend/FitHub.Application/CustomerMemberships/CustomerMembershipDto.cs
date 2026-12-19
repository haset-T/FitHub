using FitHub.Domain.Entities;

namespace FitHub.Application.CustomerMemberships;

public record CustomerMembershipDto(
    int Id,
    int CustomerRecordId,
    int MembershipPackageId,
    DateOnly StartDate,
    DateOnly EndDate,
    CustomerMembershipStatus Status,
    decimal AmountPaid,
    PaymentMethod PaymentMethod,
    decimal? OriginalPrice = null,
    decimal? DiscountPercentage = null,
    decimal? FinalPrice = null,
    string? DiscountOfferName = null,
    string? DiscountMessage = null);

public record MembershipQuoteDto(
    decimal RegularPrice,
    decimal? OriginalPrice = null,
    decimal? DiscountPercentage = null,
    decimal? FinalPrice = null,
    string? DiscountOfferName = null,
    string? DiscountMessage = null);

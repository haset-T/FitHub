using FitHub.Application.Admin;
using FitHub.Application.DiscountOffers;
using FitHub.Application.PolicySettings;
using FitHub.Domain.Entities;

namespace FitHub.Application.DailyPasses;

public class DeskDailyPassService(
    IDeskDailyPassRepository repository,
    IDailyPassSettingRepository priceRepository,
    IPolicySettingRepository policySettingRepository,
    IAuditLogger auditLogger)
{
    public const int DeskDailyPassWindowDays = 28;
    public const int DefaultMaxDatesPerSale = 6;

    private async Task<int> GetMaxDatesPerSaleAsync(CancellationToken cancellationToken)
    {
        var def = PolicySettingDefaults.ByKey[PolicySettingDefaults.DailyPassMaxDaysAhead];
        var settings = await policySettingRepository.GetAllAsync(cancellationToken);
        var raw = settings.FirstOrDefault(s => s.Key == PolicySettingDefaults.DailyPassMaxDaysAhead)?.Value;

        var maxDates = DefaultMaxDatesPerSale;
        if (int.TryParse(raw, out var parsed))
        {
            var min = def.MinInt ?? 0;
            var max = def.MaxInt ?? 30;
            maxDates = Math.Clamp(parsed, min, max);
        }

        return maxDates;
    }

    public async Task<DailyPassConfigDto?> GetConfigAsync(CancellationToken cancellationToken)
    {
        var price = await priceRepository.GetPriceAsync(cancellationToken);
        if (price is null || price <= 0)
        {
            return null;
        }

        var maxDatesPerSale = await GetMaxDatesPerSaleAsync(cancellationToken);
        var today = DiscountOfferService.TodayEthiopia();
        var windowDaysAhead = DeskDailyPassWindowDays - 1;
        return new DailyPassConfigDto(
            price.Value,
            today,
            today.AddDays(windowDaysAhead),
            windowDaysAhead,
            maxDatesPerSale,
            maxDatesPerSale,
            DeskDailyPassWindowDays);
    }

    public async Task<(DeskDailyPassQuoteDto? Quote, string? ErrorMessage)> GetQuoteAsync(
        IReadOnlyList<DateOnly> dates,
        CancellationToken cancellationToken)
    {
        var price = await priceRepository.GetPriceAsync(cancellationToken);
        if (price is null || price <= 0)
        {
            return (null, "Daily pass is currently unavailable.");
        }

        var maxDatesPerSale = await GetMaxDatesPerSaleAsync(cancellationToken);
        var today = DiscountOfferService.TodayEthiopia();
        var validationError = ValidateDates(dates, today, maxDatesPerSale);
        if (validationError is not null)
        {
            return (null, validationError);
        }

        var ordered = dates.OrderBy(d => d).ToList();
        return (new DeskDailyPassQuoteDto(
            price.Value,
            ordered.Count,
            price.Value * ordered.Count,
            ordered), null);
    }

    public async Task<CustomerDailyPassDatesDto?> GetCustomerDatesAsync(
        int customerRecordId,
        CancellationToken cancellationToken)
    {
        var customer = await repository.GetCustomerByIdAsync(customerRecordId, cancellationToken);
        if (customer is null)
        {
            return null;
        }

        var today = DiscountOfferService.TodayEthiopia();
        var dates = await repository.GetCustomerPassDatesFromAsync(customerRecordId, today, cancellationToken);
        return new CustomerDailyPassDatesDto(customerRecordId, dates);
    }

    public async Task<DeskDailyPassSaleResult> SellAsync(
        SellDailyPassRequest request,
        string receivedByUserId,
        AuditActor actor,
        CancellationToken cancellationToken)
    {
        if (request.PaymentMethod != PaymentMethod.Cash && request.PaymentMethod != PaymentMethod.BankTransfer)
        {
            return new(
                DeskDailyPassSaleStatus.InvalidPaymentMethod,
                ErrorMessage: "Choose Cash or Bank transfer as the payment method.");
        }

        var customer = await repository.GetCustomerByIdAsync(request.CustomerRecordId, cancellationToken);
        if (customer is null)
        {
            return new(
                DeskDailyPassSaleStatus.CustomerNotFound,
                ErrorMessage: "Customer record not found.");
        }

        var price = await priceRepository.GetPriceAsync(cancellationToken);
        if (price is null || price <= 0)
        {
            return new(
                DeskDailyPassSaleStatus.DailyPassUnavailable,
                ErrorMessage: "Daily pass is currently unavailable.");
        }

        var maxDatesPerSale = await GetMaxDatesPerSaleAsync(cancellationToken);
        var today = DiscountOfferService.TodayEthiopia();
        var validationError = ValidateDates(request.Dates, today, maxDatesPerSale);
        if (validationError is not null)
        {
            return new(
                DeskDailyPassSaleStatus.InvalidDates,
                ErrorMessage: validationError);
        }

        var orderedDates = request.Dates.OrderBy(d => d).ToList();
        var nowUtc = DateTime.UtcNow;
        var totalAmount = price.Value * orderedDates.Count;
        var methodWord = request.PaymentMethod switch
        {
            PaymentMethod.BankTransfer => "Bank transfer",
            PaymentMethod.Cash => "Cash",
            _ => request.PaymentMethod.ToString()
        };

        var auditEntry = auditLogger.CreateEntry(
            actor,
            action: "Sell daily pass",
            targetType: "DailyPass",
            targetId: customer.Id.ToString(),
            targetLabel: customer.FullName,
            targetRole: "Customer",
            details: $"{customer.FullName} - {orderedDates.Count} daily pass(es), {totalAmount:0.00} ETB, {methodWord}");

        var (success, paymentId, conflictReason) = await repository.TryCreateDeskSaleAsync(
            customer.Id,
            orderedDates,
            price.Value,
            request.PaymentMethod,
            receivedByUserId,
            nowUtc,
            auditEntry,
            cancellationToken);

        if (!success)
        {
            if (conflictReason == "overlap")
            {
                return new(
                    DeskDailyPassSaleStatus.OverlappingMembership,
                    ErrorMessage: "One or more selected dates overlap with an active or scheduled membership.");
            }

            return new(
                DeskDailyPassSaleStatus.DuplicateDailyPass,
                ErrorMessage: "This customer already has a daily pass for one or more of the selected dates.");
        }

        return new(
            DeskDailyPassSaleStatus.Created,
            new SellDailyPassResponse(
                paymentId,
                customer.Id,
                customer.FullName,
                customer.Phone,
                price.Value,
                orderedDates,
                totalAmount,
                methodWord,
                nowUtc));
    }

    public Task<DeskDailyPassListPageDto> GetPagedAsync(
        string filter,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var today = DiscountOfferService.TodayEthiopia();
        var normalizedFilter = filter.Trim().ToLowerInvariant();
        if (normalizedFilter is not ("today" or "upcoming" or "past"))
        {
            normalizedFilter = "today";
        }

        return repository.GetPagedAsync(normalizedFilter, search, today, page, pageSize, cancellationToken);
    }

    public Task<DeskDailyPassSummaryDto> GetSummaryAsync(CancellationToken cancellationToken)
    {
        var today = DiscountOfferService.TodayEthiopia();
        // Ethiopia is UTC+3 year-round (no DST)
        var todayStartUtc = DateTime.SpecifyKind(
            today.ToDateTime(TimeOnly.MinValue).AddHours(-3),
            DateTimeKind.Utc);
        var tomorrowStartUtc = todayStartUtc.AddDays(1);

        return repository.GetSummaryAsync(today, todayStartUtc, tomorrowStartUtc, cancellationToken);
    }

    private static string? ValidateDates(
        IReadOnlyList<DateOnly>? dates,
        DateOnly today,
        int maxDatesPerSale)
    {
        if (dates is null || dates.Count == 0)
        {
            return "Select at least 1 date.";
        }

        if (dates.Distinct().Count() != dates.Count)
        {
            return "Duplicate dates are not allowed.";
        }

        if (dates.Count > maxDatesPerSale)
        {
            return $"You can sell up to {maxDatesPerSale} days in one pass.";
        }

        var windowDaysAhead = DeskDailyPassWindowDays - 1;
        var maxDate = today.AddDays(windowDaysAhead);
        if (dates.Any(d => d < today || d > maxDate))
        {
            return $"Daily pass dates must be between today and {windowDaysAhead} days ahead.";
        }

        return null;
    }
}

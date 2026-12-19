using System.Globalization;
using FitHub.Domain.Entities;

namespace FitHub.Application.Payments;

public record AdminPaymentListResult(
    AdminPaymentsPageDto? Page = null,
    string? ErrorMessage = null);

public class AdminPaymentService(IAdminPaymentRepository repository)
{
    public async Task<AdminPaymentListResult> GetPagedAsync(
        string? status,
        string? method,
        string? fromDate,
        string? toDate,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        PaymentStatus? parsedStatus = null;
        if (!string.IsNullOrWhiteSpace(status) &&
            !string.Equals(status.Trim(), "all", StringComparison.OrdinalIgnoreCase))
        {
            if (!Enum.TryParse<PaymentStatus>(status.Trim(), ignoreCase: true, out var s) ||
                !Enum.IsDefined(s))
            {
                return new(ErrorMessage: "Invalid payment status filter.");
            }
            parsedStatus = s;
        }

        PaymentMethod? parsedMethod = null;
        if (!string.IsNullOrWhiteSpace(method) &&
            !string.Equals(method.Trim(), "all", StringComparison.OrdinalIgnoreCase))
        {
            if (!Enum.TryParse<PaymentMethod>(method.Trim(), ignoreCase: true, out var m) ||
                !Enum.IsDefined(m))
            {
                return new(ErrorMessage: "Invalid payment method filter.");
            }
            parsedMethod = m;
        }

        DateOnly? parsedFrom = null;
        if (!string.IsNullOrWhiteSpace(fromDate))
        {
            if (!DateOnly.TryParseExact(fromDate.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var f))
            {
                return new(ErrorMessage: "Please enter a valid start date (yyyy-MM-dd).");
            }
            parsedFrom = f;
        }

        DateOnly? parsedTo = null;
        if (!string.IsNullOrWhiteSpace(toDate))
        {
            if (!DateOnly.TryParseExact(toDate.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t))
            {
                return new(ErrorMessage: "Please enter a valid end date (yyyy-MM-dd).");
            }
            parsedTo = t;
        }

        if (parsedFrom.HasValue && parsedTo.HasValue && parsedFrom.Value > parsedTo.Value)
        {
            return new(ErrorMessage: "The start date cannot be after the end date.");
        }

        // Ethiopia is UTC+3: 00:00 Ethiopia = previous day 21:00 UTC
        DateTime? fromUtc = parsedFrom.HasValue
            ? parsedFrom.Value.ToDateTime(TimeOnly.MinValue).AddHours(-3)
            : null;
        DateTime? toUtcExclusive = parsedTo.HasValue
            ? parsedTo.Value.AddDays(1).ToDateTime(TimeOnly.MinValue).AddHours(-3)
            : null;

        var clampedPage = Math.Max(1, page);
        var clampedPageSize = Math.Clamp(pageSize, 1, 50);
        var trimmedSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim();

        var result = await repository.GetPagedAsync(
            new AdminPaymentQuery(
                parsedStatus,
                parsedMethod,
                fromUtc,
                toUtcExclusive,
                trimmedSearch,
                clampedPage,
                clampedPageSize),
            cancellationToken);

        return new(Page: result);
    }

    public Task<AdminPaymentDetailDto?> GetDetailByIdAsync(int id, CancellationToken cancellationToken)
    {
        return repository.GetDetailByIdAsync(id, cancellationToken);
    }
}

using System.Globalization;
using FitHub.Application.Payments;
using FitHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FitHub.Persistence.Repositories;

public class AdminPaymentRepository(FitHubDbContext context) : IAdminPaymentRepository
{
    public async Task<AdminPaymentsPageDto> GetPagedAsync(
        AdminPaymentQuery query,
        CancellationToken cancellationToken)
    {
        var baseQuery = context.Payments
            .AsNoTracking()
            .AsQueryable();

        if (query.Status.HasValue)
        {
            baseQuery = baseQuery.Where(p => p.Status == query.Status.Value);
        }

        if (query.Method.HasValue)
        {
            baseQuery = baseQuery.Where(p => p.PaymentMethod == query.Method.Value);
        }

        if (query.FromUtc.HasValue)
        {
            var fromUtc = query.FromUtc.Value;
            baseQuery = baseQuery.Where(p => (p.PaidAtUtc ?? p.CreatedAtUtc) >= fromUtc);
        }

        if (query.ToUtcExclusive.HasValue)
        {
            var toUtc = query.ToUtcExclusive.Value;
            baseQuery = baseQuery.Where(p => (p.PaidAtUtc ?? p.CreatedAtUtc) < toUtc);
        }

        if (!string.IsNullOrEmpty(query.Search))
        {
            var term = query.Search;
            baseQuery = baseQuery.Where(p =>
                p.CustomerRecord.FullName.Contains(term) ||
                (p.CustomerRecord.Email != null && p.CustomerRecord.Email.Contains(term)) ||
                p.CustomerRecord.Phone.Contains(term));
        }

        var totalCount = await baseQuery.CountAsync(cancellationToken);

        var paidStats = await baseQuery
            .Where(p => p.Status == PaymentStatus.Paid)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                TotalAmount = g.Sum(p => p.AmountPaid),
                Count = g.Count()
            })
            .FirstOrDefaultAsync(cancellationToken);

        var needsReviewCount = await baseQuery
            .CountAsync(p => p.Status == PaymentStatus.PaidNeedsReview, cancellationToken);

        var rows = await baseQuery
            .OrderByDescending(p => p.PaidAtUtc ?? p.CreatedAtUtc)
            .ThenByDescending(p => p.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(p => new
            {
                p.Id,
                CustomerName = p.CustomerRecord.FullName,
                CustomerEmail = p.CustomerRecord.Email,
                CustomerPhone = p.CustomerRecord.Phone,
                p.AmountPaid,
                p.Currency,
                p.PaymentMethod,
                p.Status,
                EffectiveUtc = p.PaidAtUtc ?? p.CreatedAtUtc,
                p.TxRef
            })
            .ToListAsync(cancellationToken);

        var items = rows.Select(r => new AdminPaymentListItemDto(
            r.Id,
            r.CustomerName,
            r.CustomerEmail,
            r.CustomerPhone,
            r.AmountPaid,
            r.Currency,
            r.PaymentMethod.ToString(),
            r.Status.ToString(),
            FormatEthiopiaDateTime(r.EffectiveUtc),
            r.TxRef)).ToList();

        return new AdminPaymentsPageDto(
            items,
            totalCount,
            paidStats?.TotalAmount ?? 0m,
            paidStats?.Count ?? 0,
            needsReviewCount,
            query.Page,
            query.PageSize);
    }

    public async Task<AdminPaymentDetailDto?> GetDetailByIdAsync(
        int id,
        CancellationToken cancellationToken)
    {
        var payment = await context.Payments
            .AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => new
            {
                p.Id,
                CustomerName = p.CustomerRecord.FullName,
                CustomerEmail = p.CustomerRecord.Email,
                CustomerPhone = p.CustomerRecord.Phone,
                p.AmountPaid,
                p.Currency,
                p.PaymentMethod,
                p.Status,
                p.TxRef,
                p.CreatedAtUtc,
                p.PaidAtUtc,
                p.ReceivedByUserId,
                Items = p.Items.Select(i => new
                {
                    i.ItemType,
                    i.MembershipPackageId,
                    i.Quantity,
                    i.OriginalUnitPrice,
                    i.DiscountPercentage,
                    i.UnitPrice,
                    i.LineTotal,
                    i.StartDate,
                    i.DailyPassDatesCsv
                }).ToList()
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (payment is null)
        {
            return null;
        }

        string? receivedBy = null;
        if (!string.IsNullOrEmpty(payment.ReceivedByUserId))
        {
            var staff = await context.Users
                .AsNoTracking()
                .Where(u => u.Id == payment.ReceivedByUserId)
                .Select(u => new { u.FullName, u.Email })
                .FirstOrDefaultAsync(cancellationToken);

            receivedBy = !string.IsNullOrWhiteSpace(staff?.FullName)
                ? staff.FullName
                : staff?.Email;
        }

        var packageIds = payment.Items
            .Where(i => i.MembershipPackageId.HasValue)
            .Select(i => i.MembershipPackageId!.Value)
            .Distinct()
            .ToList();

        var packageNames = packageIds.Count > 0
            ? await context.MembershipPackages
                .AsNoTracking()
                .Where(pkg => packageIds.Contains(pkg.Id))
                .ToDictionaryAsync(pkg => pkg.Id, pkg => pkg.Name, cancellationToken)
            : new Dictionary<int, string>();

        var itemDtos = payment.Items.Select(i =>
        {
            string name;
            if (i.ItemType == PaymentItemType.Membership)
            {
                name = i.MembershipPackageId.HasValue &&
                       packageNames.TryGetValue(i.MembershipPackageId.Value, out var pkgName)
                    ? pkgName
                    : "Membership";
            }
            else
            {
                name = string.IsNullOrWhiteSpace(i.DailyPassDatesCsv)
                    ? "Daily pass"
                    : $"Daily pass ({i.DailyPassDatesCsv})";
            }

            return new AdminPaymentItemDto(
                name,
                i.ItemType.ToString(),
                i.Quantity,
                i.OriginalUnitPrice,
                i.DiscountPercentage,
                i.UnitPrice,
                i.LineTotal,
                i.StartDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                i.DailyPassDatesCsv);
        }).ToList();

        return new AdminPaymentDetailDto(
            payment.Id,
            payment.CustomerName,
            payment.CustomerEmail,
            payment.CustomerPhone,
            payment.AmountPaid,
            payment.Currency,
            payment.PaymentMethod.ToString(),
            payment.Status.ToString(),
            payment.TxRef,
            FormatEthiopiaDateTime(payment.CreatedAtUtc),
            payment.PaidAtUtc.HasValue ? FormatEthiopiaDateTime(payment.PaidAtUtc.Value) : null,
            receivedBy,
            itemDtos);
    }

    private static string FormatEthiopiaDateTime(DateTime utc) =>
        utc.AddHours(3).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
}

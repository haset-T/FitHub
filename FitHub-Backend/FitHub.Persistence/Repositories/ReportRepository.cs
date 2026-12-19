using FitHub.Application.Reports;
using FitHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FitHub.Persistence.Repositories;

public sealed class ReportRepository(FitHubDbContext db) : IReportRepository
{
    public async Task<RevenueRawAggregation> GetRevenueAggregationAsync(
        DateTime fromUtc,
        DateTime toEndExclusiveUtc,
        bool groupByDay,
        CancellationToken cancellationToken)
    {
        var paidQuery = db.Payments
            .AsNoTracking()
            .Where(p => p.Status == PaymentStatus.Paid)
            .Where(p => (p.PaidAtUtc ?? p.CreatedAtUtc) >= fromUtc
                     && (p.PaidAtUtc ?? p.CreatedAtUtc) < toEndExclusiveUtc);

        var paidSummary = await paidQuery
            .GroupBy(_ => 1)
            .Select(g => new
            {
                TotalRevenue = g.Sum(p => p.AmountPaid),
                PaidCount = g.Count()
            })
            .FirstOrDefaultAsync(cancellationToken);

        var needsReviewSummary = await db.Payments
            .AsNoTracking()
            .Where(p => p.Status == PaymentStatus.PaidNeedsReview)
            .Where(p => (p.PaidAtUtc ?? p.CreatedAtUtc) >= fromUtc
                     && (p.PaidAtUtc ?? p.CreatedAtUtc) < toEndExclusiveUtc)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Count = g.Count(),
                Amount = g.Sum(p => p.AmountPaid)
            })
            .FirstOrDefaultAsync(cancellationToken);

        List<PeriodAggregateRow> periodRows;
        if (groupByDay)
        {
            periodRows = await paidQuery
                .GroupBy(p => new
                {
                    Year = (p.PaidAtUtc ?? p.CreatedAtUtc).AddHours(3).Year,
                    Month = (p.PaidAtUtc ?? p.CreatedAtUtc).AddHours(3).Month,
                    Day = (p.PaidAtUtc ?? p.CreatedAtUtc).AddHours(3).Day
                })
                .Select(g => new PeriodAggregateRow(
                    g.Key.Year,
                    g.Key.Month,
                    g.Key.Day,
                    g.Sum(p => p.AmountPaid),
                    g.Count()))
                .ToListAsync(cancellationToken);
        }
        else
        {
            periodRows = await paidQuery
                .GroupBy(p => new
                {
                    Year = (p.PaidAtUtc ?? p.CreatedAtUtc).AddHours(3).Year,
                    Month = (p.PaidAtUtc ?? p.CreatedAtUtc).AddHours(3).Month
                })
                .Select(g => new PeriodAggregateRow(
                    g.Key.Year,
                    g.Key.Month,
                    null,
                    g.Sum(p => p.AmountPaid),
                    g.Count()))
                .ToListAsync(cancellationToken);
        }

        var methodRows = await paidQuery
            .GroupBy(p => p.PaymentMethod)
            .Select(g => new MethodAggregateRow(
                g.Key,
                g.Sum(p => p.AmountPaid),
                g.Count()))
            .ToListAsync(cancellationToken);

        var paidItemsQuery = db.PaymentItems
            .AsNoTracking()
            .Where(i => i.Payment.Status == PaymentStatus.Paid)
            .Where(i => (i.Payment.PaidAtUtc ?? i.Payment.CreatedAtUtc) >= fromUtc
                     && (i.Payment.PaidAtUtc ?? i.Payment.CreatedAtUtc) < toEndExclusiveUtc);

        var itemTypeRows = await paidItemsQuery
            .GroupBy(i => i.ItemType)
            .Select(g => new ItemTypeAggregateRow(
                g.Key,
                g.Sum(i => i.LineTotal),
                g.Count()))
            .ToListAsync(cancellationToken);

        var discountSummary = await paidItemsQuery
            .Where(i => i.OriginalUnitPrice != null && i.DiscountPercentage > 0)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Amount = g.Sum(i => i.OriginalUnitPrice!.Value * i.Quantity - i.LineTotal),
                ItemCount = g.Count()
            })
            .FirstOrDefaultAsync(cancellationToken);

        var otherSummary = await paidQuery
            .Select(p => new
            {
                Residual = p.AmountPaid - (p.Items.Sum(i => (decimal?)i.LineTotal) ?? 0m)
            })
            .Where(x => x.Residual != 0m)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Revenue = g.Sum(x => x.Residual),
                Count = g.Count()
            })
            .FirstOrDefaultAsync(cancellationToken);

        return new RevenueRawAggregation(
            TotalRevenue: paidSummary?.TotalRevenue ?? 0m,
            PaidCount: paidSummary?.PaidCount ?? 0,
            NeedsReviewCount: needsReviewSummary?.Count ?? 0,
            NeedsReviewAmount: needsReviewSummary?.Amount ?? 0m,
            DiscountsGivenAmount: discountSummary?.Amount ?? 0m,
            DiscountsGivenItemCount: discountSummary?.ItemCount ?? 0,
            PeriodRows: periodRows,
            MethodRows: methodRows,
            ItemTypeRows: itemTypeRows,
            OtherRevenue: otherSummary?.Revenue ?? 0m,
            OtherPaymentsCount: otherSummary?.Count ?? 0);
    }
}

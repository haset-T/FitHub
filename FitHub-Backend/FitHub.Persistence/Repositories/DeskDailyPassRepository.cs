using System.Globalization;
using FitHub.Application.DailyPasses;
using FitHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FitHub.Persistence.Repositories;

public class DeskDailyPassRepository(FitHubDbContext context) : IDeskDailyPassRepository
{
    public Task<CustomerBasicInfo?> GetCustomerByIdAsync(
        int customerRecordId,
        CancellationToken cancellationToken)
    {
        return context.CustomerRecords
            .AsNoTracking()
            .Where(c => c.Id == customerRecordId)
            .Select(c => new CustomerBasicInfo(c.Id, c.FullName, c.Phone))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<DateOnly>> GetCustomerPassDatesFromAsync(
        int customerRecordId,
        DateOnly fromDate,
        CancellationToken cancellationToken)
    {
        return await context.DailyPasses
            .AsNoTracking()
            .Where(d => d.CustomerRecordId == customerRecordId && d.PassDate >= fromDate)
            .OrderBy(d => d.PassDate)
            .Select(d => d.PassDate)
            .ToListAsync(cancellationToken);
    }

    public async Task<(bool Success, int PaymentId, string? ConflictReason)> TryCreateDeskSaleAsync(
        int customerRecordId,
        IReadOnlyList<DateOnly> orderedDates,
        decimal unitPrice,
        PaymentMethod paymentMethod,
        string receivedByUserId,
        DateTime nowUtc,
        StaffAuditLog? auditLog,
        CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        var lockResource = $"FitHub.DailyPass.{customerRecordId}";
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"""
            DECLARE @result int;
            EXEC @result = sp_getapplock
                @Resource = {lockResource},
                @LockMode = 'Exclusive',
                @LockOwner = 'Transaction',
                @LockTimeout = 10000;
            IF @result < 0
                THROW 50001, 'Could not acquire daily pass lock.', 1;
            """,
            cancellationToken);

        var hasExisting = await context.DailyPasses.AnyAsync(
            d => d.CustomerRecordId == customerRecordId && orderedDates.Contains(d.PassDate),
            cancellationToken);

        if (hasExisting)
        {
            await transaction.RollbackAsync(cancellationToken);
            return (false, 0, "duplicate");
        }

        var hasOverlap = await context.CustomerMemberships.AnyAsync(
            m => m.CustomerRecordId == customerRecordId &&
                 (m.Status == CustomerMembershipStatus.Active || m.Status == CustomerMembershipStatus.Scheduled) &&
                 orderedDates.Any(d => d >= m.StartDate && d <= m.EndDate),
            cancellationToken);

        if (hasOverlap)
        {
            await transaction.RollbackAsync(cancellationToken);
            return (false, 0, "overlap");
        }

        var totalAmount = unitPrice * orderedDates.Count;
        var csv = string.Join(
            ",",
            orderedDates.Select(d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));

        var payment = new Payment
        {
            CustomerRecordId = customerRecordId,
            AmountPaid = totalAmount,
            Currency = "ETB",
            PaymentMethod = paymentMethod,
            Status = PaymentStatus.Paid,
            ReceivedByUserId = receivedByUserId,
            CreatedAtUtc = nowUtc,
            PaidAtUtc = nowUtc,
            Items =
            [
                new PaymentItem
                {
                    ItemType = PaymentItemType.DailyPass,
                    DailyPassDatesCsv = csv,
                    UnitPrice = unitPrice,
                    Quantity = orderedDates.Count,
                    LineTotal = totalAmount
                }
            ]
        };

        context.Payments.Add(payment);
        await context.SaveChangesAsync(cancellationToken);

        var passes = orderedDates.Select(date => new DailyPass
        {
            CustomerRecordId = customerRecordId,
            PaymentId = payment.Id,
            PassDate = date,
            CreatedAtUtc = nowUtc
        });

        context.DailyPasses.AddRange(passes);
        if (auditLog is not null)
        {
            context.StaffAuditLogs.Add(auditLog);
        }
        await context.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        return (true, payment.Id, null);
    }

    public async Task<DeskDailyPassListPageDto> GetPagedAsync(
        string filter,
        string? search,
        DateOnly today,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var query = context.DailyPasses
            .AsNoTracking()
            .AsQueryable();

        query = filter switch
        {
            "upcoming" => query.Where(d => d.PassDate > today),
            "past" => query.Where(d => d.PassDate < today),
            _ => query.Where(d => d.PassDate == today)
        };

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(d =>
                d.CustomerRecord.FullName.Contains(term) ||
                d.CustomerRecord.Phone.Contains(term));
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var rawItems = await query
            .OrderByDescending(d => d.CreatedAtUtc)
            .ThenByDescending(d => d.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(d => new
            {
                d.Id,
                d.PaymentId,
                d.CustomerRecordId,
                CustomerName = d.CustomerRecord.FullName,
                CustomerPhone = d.CustomerRecord.Phone,
                d.PassDate,
                d.Payment.PaymentMethod,
                UnitPrice = d.Payment.Items
                    .Where(i => i.ItemType == PaymentItemType.DailyPass)
                    .Select(i => i.UnitPrice)
                    .FirstOrDefault(),
                d.CreatedAtUtc
            })
            .ToListAsync(cancellationToken);

        var items = rawItems.Select(x => new DeskDailyPassListItemDto(
            x.Id,
            x.PaymentId,
            x.CustomerRecordId,
            x.CustomerName,
            x.CustomerPhone,
            x.PassDate,
            x.PassDate == today ? "Valid today" : x.PassDate > today ? "Upcoming" : "Past",
            x.PaymentMethod.ToString(),
            x.UnitPrice,
            x.CreatedAtUtc)).ToList();

        return new DeskDailyPassListPageDto(items, totalCount, page, pageSize, today);
    }

    public async Task<DeskDailyPassSummaryDto> GetSummaryAsync(
        DateOnly today,
        DateTime todayStartUtc,
        DateTime tomorrowStartUtc,
        CancellationToken cancellationToken)
    {
        var passesToday = await context.DailyPasses
            .AsNoTracking()
            .CountAsync(d => d.PassDate == today, cancellationToken);

        var upcomingPasses = await context.DailyPasses
            .AsNoTracking()
            .CountAsync(d => d.PassDate > today, cancellationToken);

        var soldTodayQuery = context.DailyPasses
            .AsNoTracking()
            .Where(d => d.CreatedAtUtc >= todayStartUtc && d.CreatedAtUtc < tomorrowStartUtc);

        var soldTodayCount = await soldTodayQuery.CountAsync(cancellationToken);

        var revenueToday = await context.PaymentItems
            .AsNoTracking()
            .Where(i => i.ItemType == PaymentItemType.DailyPass &&
                        i.Payment.Status == PaymentStatus.Paid &&
                        i.Payment.PaidAtUtc >= todayStartUtc &&
                        i.Payment.PaidAtUtc < tomorrowStartUtc)
            .SumAsync(i => (decimal?)i.LineTotal, cancellationToken) ?? 0m;

        return new DeskDailyPassSummaryDto(
            passesToday,
            upcomingPasses,
            soldTodayCount,
            revenueToday,
            today);
    }
}

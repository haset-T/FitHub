using System.Globalization;
using FitHub.Application.Payments;
using FitHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FitHub.Persistence.Repositories;

public class OnlinePaymentRepository(FitHubDbContext context) : IOnlinePaymentRepository
{
    public Task<CustomerRecord?> GetCustomerByUserIdAsync(
        string userId,
        CancellationToken cancellationToken)
    {
        return context.CustomerRecords
            .FirstOrDefaultAsync(c => c.UserId == userId, cancellationToken);
    }

    public Task<MembershipPackage?> GetPackageByIdAsync(
        int packageId,
        CancellationToken cancellationToken)
    {
        return context.MembershipPackages
            .FirstOrDefaultAsync(p => p.Id == packageId, cancellationToken);
    }

    public async Task<decimal?> GetDailyPassPriceAsync(CancellationToken cancellationToken)
    {
        var setting = await context.DailyPassSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == 1, cancellationToken);
        return setting?.Price;
    }

    public Task<bool> HasActiveOrOverlappingMembershipAsync(
        int customerRecordId,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken cancellationToken)
    {
        return context.CustomerMemberships.AnyAsync(m =>
            m.CustomerRecordId == customerRecordId &&
            (m.Status == CustomerMembershipStatus.Active || m.Status == CustomerMembershipStatus.Scheduled) &&
            m.StartDate <= endDate &&
            m.EndDate >= startDate,
            cancellationToken);
    }

    public Task<bool> HasExistingDailyPassesAsync(
        int customerRecordId,
        IReadOnlyCollection<DateOnly> dates,
        CancellationToken cancellationToken)
    {
        return context.DailyPasses.AnyAsync(d =>
            d.CustomerRecordId == customerRecordId &&
            dates.Contains(d.PassDate),
            cancellationToken);
    }

    public async Task AddPendingPaymentAsync(Payment payment, CancellationToken cancellationToken)
    {
        context.Payments.Add(payment);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> TryAddPendingDiscountedPaymentAsync(
        Payment payment,
        int discountOfferId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await AcquireDiscountUseLockAsync(payment.CustomerRecordId, discountOfferId, cancellationToken);

        var alreadyUsed = await context.PaymentItems.AnyAsync(
            i => i.DiscountOfferId == discountOfferId
                 && i.Payment.CustomerRecordId == payment.CustomerRecordId
                 && i.Payment.Status == PaymentStatus.Paid,
            cancellationToken);

        if (alreadyUsed)
        {
            return false;
        }

        context.Payments.Add(payment);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    private Task AcquireDiscountUseLockAsync(
        int customerRecordId,
        int discountOfferId,
        CancellationToken cancellationToken)
    {
        var resource = $"FitHub.DiscountUse.{customerRecordId}.{discountOfferId}";
        return context.Database.ExecuteSqlInterpolatedAsync(
            $"""
            DECLARE @result int;
            EXEC @result = sp_getapplock
                @Resource = {resource},
                @LockMode = 'Exclusive',
                @LockOwner = 'Transaction',
                @LockTimeout = 10000;
            IF @result < 0 THROW 50000, 'Could not lock discount usage.', 1;
            """,
            cancellationToken);
    }

    public Task<Payment?> GetPaymentByTxRefForCustomerAsync(
        string txRef,
        int customerRecordId,
        CancellationToken cancellationToken)
    {
        return context.Payments
            .Include(p => p.Items)
            .FirstOrDefaultAsync(p => p.TxRef == txRef && p.CustomerRecordId == customerRecordId, cancellationToken);
    }

    public async Task MarkFailedIfPendingAsync(int paymentId, CancellationToken cancellationToken)
    {
        await context.Payments
            .Where(p => p.Id == paymentId && p.Status == PaymentStatus.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, PaymentStatus.Failed), cancellationToken);
    }

    public async Task<AtomicCompleteStatus> CompletePaymentAtomicallyAsync(
        int paymentId,
        DateTime paidAtUtc,
        DateOnly todayEthiopia,
        CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        var updated = await context.Payments
            .Where(p => p.Id == paymentId && p.Status == PaymentStatus.Pending)
            .ExecuteUpdateAsync(s => s
                .SetProperty(p => p.Status, PaymentStatus.Paid)
                .SetProperty(p => p.PaidAtUtc, paidAtUtc),
                cancellationToken);

        if (updated == 0)
        {
            return AtomicCompleteStatus.AlreadyProcessed;
        }

        var payment = await context.Payments
            .Include(p => p.Items)
            .FirstAsync(p => p.Id == paymentId, cancellationToken);

        var item = payment.Items.FirstOrDefault();
        if (item is null)
        {
            payment.Status = PaymentStatus.PaidNeedsReview;
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return AtomicCompleteStatus.PaidNeedsReview;
        }

        if (item.ItemType == PaymentItemType.Membership)
        {
            if (item.MembershipPackageId is null || item.StartDate is null)
            {
                payment.Status = PaymentStatus.PaidNeedsReview;
                await context.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return AtomicCompleteStatus.PaidNeedsReview;
            }

            if (item.DiscountOfferId.HasValue)
            {
                await AcquireDiscountUseLockAsync(payment.CustomerRecordId, item.DiscountOfferId.Value, cancellationToken);
                // Check if another PAID payment already used this offer (rare race if two Chapa checkouts ran concurrently).
                // Even if already used, we MUST still complete and create the membership because the customer already paid in Chapa.
                _ = await context.PaymentItems.AnyAsync(
                    i => i.Id != item.Id
                         && i.DiscountOfferId == item.DiscountOfferId.Value
                         && i.Payment.CustomerRecordId == payment.CustomerRecordId
                         && i.Payment.Status == PaymentStatus.Paid,
                    cancellationToken);
            }

            var package = await context.MembershipPackages
                .FirstOrDefaultAsync(p => p.Id == item.MembershipPackageId.Value, cancellationToken);

            var startDate = item.StartDate.Value;
            if (package is null || !package.IsActive || startDate < todayEthiopia)
            {
                payment.Status = PaymentStatus.PaidNeedsReview;
                await context.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return AtomicCompleteStatus.PaidNeedsReview;
            }

            var endDate = startDate.AddMonths(package.DurationInMonths).AddDays(-1);
            var hasOverlap = await HasActiveOrOverlappingMembershipAsync(
                payment.CustomerRecordId,
                startDate,
                endDate,
                cancellationToken);

            if (hasOverlap)
            {
                payment.Status = PaymentStatus.PaidNeedsReview;
                await context.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return AtomicCompleteStatus.PaidNeedsReview;
            }

            var freezePolicyKey = package.DurationInMonths >= 3
                ? "freeze.days_3_months_plus"
                : "freeze.days_1_month";
            var defaultFreezeDays = package.DurationInMonths >= 3 ? 30 : 7;
            var rawFreezeDays = await context.PolicySettings
                .AsNoTracking()
                .Where(s => s.Key == freezePolicyKey)
                .Select(s => s.Value)
                .FirstOrDefaultAsync(cancellationToken);
            var freezeDaysAllowed = int.TryParse(rawFreezeDays, out var parsedFreezeDays) && parsedFreezeDays >= 0
                ? parsedFreezeDays
                : defaultFreezeDays;

            var membership = new CustomerMembership
            {
                CustomerRecordId = payment.CustomerRecordId,
                MembershipPackageId = package.Id,
                StartDate = startDate,
                EndDate = endDate,
                Status = startDate > todayEthiopia
                    ? CustomerMembershipStatus.Scheduled
                    : CustomerMembershipStatus.Active,
                FreezeDaysAllowed = freezeDaysAllowed,
                FreezeDaysUsed = 0,
                CreatedAtUtc = DateTime.UtcNow
            };

            context.CustomerMemberships.Add(membership);
            await context.SaveChangesAsync(cancellationToken);

            payment.CustomerMembershipId = membership.Id;
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return AtomicCompleteStatus.Completed;
        }

        if (item.ItemType == PaymentItemType.DailyPass)
        {
            var dates = ParseDates(item.DailyPassDatesCsv);
            var maxDate = todayEthiopia.AddDays(6);

            if (dates.Count == 0 || dates.Any(d => d < todayEthiopia || d > maxDate))
            {
                payment.Status = PaymentStatus.PaidNeedsReview;
                await context.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return AtomicCompleteStatus.PaidNeedsReview;
            }

            var hasExistingPass = await HasExistingDailyPassesAsync(payment.CustomerRecordId, dates, cancellationToken);
            var hasMembershipOverlap = await context.CustomerMemberships.AnyAsync(m =>
                m.CustomerRecordId == payment.CustomerRecordId &&
                (m.Status == CustomerMembershipStatus.Active || m.Status == CustomerMembershipStatus.Scheduled) &&
                dates.Any(d => m.StartDate <= d && m.EndDate >= d),
                cancellationToken);

            if (hasExistingPass || hasMembershipOverlap)
            {
                payment.Status = PaymentStatus.PaidNeedsReview;
                await context.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return AtomicCompleteStatus.PaidNeedsReview;
            }

            var nowUtc = DateTime.UtcNow;
            foreach (var date in dates)
            {
                context.DailyPasses.Add(new DailyPass
                {
                    CustomerRecordId = payment.CustomerRecordId,
                    PaymentId = payment.Id,
                    PassDate = date,
                    CreatedAtUtc = nowUtc
                });
            }

            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return AtomicCompleteStatus.Completed;
        }

        payment.Status = PaymentStatus.PaidNeedsReview;
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return AtomicCompleteStatus.PaidNeedsReview;
    }

    private static List<DateOnly> ParseDates(string? csv)
    {
        if (string.IsNullOrWhiteSpace(csv))
        {
            return [];
        }

        var result = new List<DateOnly>();
        foreach (var part in csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (DateOnly.TryParseExact(part, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
            {
                result.Add(d);
            }
        }
        return result;
    }
}

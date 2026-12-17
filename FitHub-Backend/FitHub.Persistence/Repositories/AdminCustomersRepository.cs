using FitHub.Application.Admin;
using FitHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FitHub.Persistence.Repositories;

public class AdminCustomersRepository(FitHubDbContext context) : IAdminCustomersRepository
{
    public async Task<AdminCustomerListResponseDto> GetCustomersAsync(
        string? search,
        string status,
        int page,
        int pageSize,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var query = context.CustomerRecords.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(c =>
                c.FullName.Contains(term) ||
                c.Phone.Contains(term));
        }

        if (status == "active")
        {
            query = query.Where(c => context.CustomerMemberships.Any(m =>
                m.CustomerRecordId == c.Id &&
                m.Status == CustomerMembershipStatus.Active &&
                m.StartDate <= today &&
                m.EndDate >= today));
        }
        else if (status == "scheduled")
        {
            query = query.Where(c =>
                !context.CustomerMemberships.Any(m =>
                    m.CustomerRecordId == c.Id &&
                    m.Status == CustomerMembershipStatus.Active &&
                    m.StartDate <= today &&
                    m.EndDate >= today) &&
                context.CustomerMemberships.Any(m =>
                    m.CustomerRecordId == c.Id &&
                    (m.Status == CustomerMembershipStatus.Scheduled ||
                     (m.Status != CustomerMembershipStatus.Cancelled && m.StartDate > today))));
        }
        else if (status == "ended")
        {
            query = query.Where(c =>
                context.CustomerMemberships.Any(m => m.CustomerRecordId == c.Id) &&
                !context.CustomerMemberships.Any(m =>
                    m.CustomerRecordId == c.Id &&
                    m.Status == CustomerMembershipStatus.Active &&
                    m.StartDate <= today &&
                    m.EndDate >= today) &&
                !context.CustomerMemberships.Any(m =>
                    m.CustomerRecordId == c.Id &&
                    (m.Status == CustomerMembershipStatus.Scheduled ||
                     (m.Status != CustomerMembershipStatus.Cancelled && m.StartDate > today))));
        }
        else if (status == "none")
        {
            query = query.Where(c => !context.CustomerMemberships.Any(m => m.CustomerRecordId == c.Id));
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var rows = await query
            .OrderByDescending(c => c.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new
            {
                c.Id,
                c.FullName,
                c.Phone,
                c.Email,
                HasAnyMembership = context.CustomerMemberships.Any(m => m.CustomerRecordId == c.Id),
                HasActive = context.CustomerMemberships.Any(m =>
                    m.CustomerRecordId == c.Id &&
                    m.Status == CustomerMembershipStatus.Active &&
                    m.StartDate <= today &&
                    m.EndDate >= today),
                HasScheduled = context.CustomerMemberships.Any(m =>
                    m.CustomerRecordId == c.Id &&
                    (m.Status == CustomerMembershipStatus.Scheduled ||
                     (m.Status != CustomerMembershipStatus.Cancelled && m.StartDate > today))),
                CurrentEndDate = context.CustomerMemberships
                    .Where(m =>
                        m.CustomerRecordId == c.Id &&
                        m.Status == CustomerMembershipStatus.Active &&
                        m.StartDate <= today &&
                        m.EndDate >= today)
                    .OrderByDescending(m => m.EndDate)
                    .Select(m => (DateOnly?)m.EndDate)
                    .FirstOrDefault(),
                FirstMembershipAtUtc = context.CustomerMemberships
                    .Where(m => m.CustomerRecordId == c.Id)
                    .Min(m => m.CreatedAtUtc)
            })
            .ToListAsync(cancellationToken);

        var items = rows.Select(r =>
        {
            var membershipStatus = r.HasActive
                ? "active"
                : r.HasScheduled
                    ? "scheduled"
                    : r.HasAnyMembership
                        ? "ended"
                        : "none";

            int? daysLeft = r.CurrentEndDate.HasValue
                ? r.CurrentEndDate.Value.DayNumber - today.DayNumber
                : null;

            return new AdminCustomerListItemDto(
                r.Id,
                r.FullName,
                r.Phone,
                r.Email,
                membershipStatus,
                r.CurrentEndDate,
                daysLeft,
                r.FirstMembershipAtUtc);
        }).ToList();

        return new AdminCustomerListResponseDto(items, totalCount, page, pageSize);
    }

    public async Task<AdminCustomerDetailsDto?> GetCustomerDetailsAsync(
        int customerId,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var customer = await context.CustomerRecords
            .AsNoTracking()
            .Where(c => c.Id == customerId)
            .Select(c => new
            {
                c.Id,
                c.FullName,
                c.Phone,
                c.Email
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (customer is null)
        {
            return null;
        }

        var memberships = await context.CustomerMemberships
            .AsNoTracking()
            .Where(m => m.CustomerRecordId == customerId)
            .OrderByDescending(m => m.StartDate)
            .ThenByDescending(m => m.Id)
            .Select(m => new
            {
                PackageName = m.MembershipPackage.Name,
                m.StartDate,
                m.EndDate,
                m.Status,
                m.CreatedAtUtc
            })
            .ToListAsync(cancellationToken);

        var firstMembershipAtUtc = memberships
            .Where(m => m.CreatedAtUtc.HasValue)
            .Select(m => m.CreatedAtUtc)
            .OrderBy(d => d)
            .FirstOrDefault();

        var history = memberships.Select(m =>
        {
            var isActive = m.Status == CustomerMembershipStatus.Active &&
                           m.StartDate <= today &&
                           m.EndDate >= today;
            var isScheduled = !isActive &&
                              (m.Status == CustomerMembershipStatus.Scheduled ||
                               (m.Status != CustomerMembershipStatus.Cancelled && m.StartDate > today));

            var statusLabel = isActive
                ? "active"
                : isScheduled
                    ? "scheduled"
                    : "ended";

            int? daysLeft = isActive ? m.EndDate.DayNumber - today.DayNumber : null;

            return new AdminCustomerMembershipDto(
                m.PackageName,
                m.StartDate,
                m.EndDate,
                daysLeft,
                statusLabel);
        }).ToList();

        var currentMembership = history.FirstOrDefault(m => m.Status == "active");

        var payments = await context.Payments
            .AsNoTracking()
            .Where(p => p.CustomerRecordId == customerId)
            .OrderByDescending(p => p.PaidAtUtc ?? p.CreatedAtUtc)
            .ThenByDescending(p => p.Id)
            .Take(10)
            .Select(p => new AdminCustomerPaymentDto(
                p.PaidAtUtc ?? p.CreatedAtUtc,
                p.AmountPaid,
                p.Status.ToString(),
                p.PaymentMethod.ToString()))
            .ToListAsync(cancellationToken);

        var profile = new AdminCustomerProfileDto(
            customer.Id,
            customer.FullName,
            customer.Phone,
            customer.Email,
            firstMembershipAtUtc);

        return new AdminCustomerDetailsDto(profile, currentMembership, history, payments);
    }
}

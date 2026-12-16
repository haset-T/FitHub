using FitHub.Domain.Entities;

namespace FitHub.Application.CustomerMemberships;

public enum AssignMembershipStatus
{
    Created,
    CustomerNotFound,
    PackageNotFound,
    PackageInactive,
    OverlappingMembership,
    StartDateInPast
}

public record AssignMembershipResult(
    AssignMembershipStatus Status,
    CustomerMembershipDto? Membership = null);

public class CustomerMembershipService(ICustomerMembershipRepository repository)
{
    public async Task<AssignMembershipResult> AssignAsync(
        AssignMembershipRequest request,
        string receivedByUserId,
        CancellationToken cancellationToken)
    {
        if (!await repository.CustomerExistsAsync(request.CustomerRecordId, cancellationToken))
        {
            return new(AssignMembershipStatus.CustomerNotFound);
        }

        var package = await repository.GetPackageByIdAsync(request.MembershipPackageId, cancellationToken);
        if (package is null)
        {
            return new(AssignMembershipStatus.PackageNotFound);
        }

        if (!package.IsActive)
        {
            return new(AssignMembershipStatus.PackageInactive);
        }

        // Ethiopia is UTC+3
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));
        var startDate = request.StartDate ?? today;

        if (startDate < today)
        {
            return new(AssignMembershipStatus.StartDateInPast);
        }

        // The end date is the last day the member can use
        var endDate = startDate.AddMonths(package.DurationInMonths).AddDays(-1);

        if (await repository.HasActiveOrOverlappingMembershipAsync(
            request.CustomerRecordId,
            startDate,
            endDate,
            cancellationToken))
        {
            return new(AssignMembershipStatus.OverlappingMembership);
        }

        var status = startDate > today
            ? CustomerMembershipStatus.Scheduled
            : CustomerMembershipStatus.Active;

        var membership = new CustomerMembership
        {
            CustomerRecordId = request.CustomerRecordId,
            MembershipPackageId = request.MembershipPackageId,
            StartDate = startDate,
            EndDate = endDate,
            Status = status,
            CreatedAtUtc = DateTime.UtcNow
        };

        var payment = new Payment
        {
            CustomerRecordId = request.CustomerRecordId,
            AmountPaid = package.Price,
            Currency = "ETB",
            PaymentMethod = request.PaymentMethod,
            Status = PaymentStatus.Paid,
            CreatedAtUtc = DateTime.UtcNow,
            PaidAtUtc = DateTime.UtcNow,
            ReceivedByUserId = receivedByUserId
        };

        await repository.AddAsync(membership, payment, cancellationToken);

        return new(
            AssignMembershipStatus.Created,
            new CustomerMembershipDto(
                membership.Id,
                membership.CustomerRecordId,
                membership.MembershipPackageId,
                membership.StartDate,
                membership.EndDate,
                membership.Status,
                payment.AmountPaid,
                payment.PaymentMethod));
    }

    public async Task<IReadOnlyList<MyMembershipDto>> GetMyMembershipsAsync(
        string userId,
        CancellationToken cancellationToken)
    {
        var memberships = await repository.GetByUserIdAsync(userId, cancellationToken);

        // Ethiopia is UTC+3
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));

        return memberships.Select(m =>
        {
            int? daysLeft = m.Status == CustomerMembershipStatus.Active
                ? Math.Max(0, m.EndDate.DayNumber - today.DayNumber + 1)
                : null;

            int? daysUntilStart = m.Status == CustomerMembershipStatus.Scheduled
                ? Math.Max(0, m.StartDate.DayNumber - today.DayNumber)
                : null;

            return new MyMembershipDto(
                m.Id,
                m.MembershipPackage.Name,
                m.StartDate,
                m.EndDate,
                m.Status,
                daysLeft,
                daysUntilStart);
        }).ToList();
    }

    public async Task<IReadOnlyList<RecentMembershipDto>> GetRecentAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var memberships = await repository.GetRecentAsync(page, pageSize, cancellationToken);

        return memberships.Select(m => new RecentMembershipDto(
            m.Id,
            m.CustomerRecordId,
            m.CustomerRecord.FullName,
            m.CustomerRecord.Phone,
            m.MembershipPackage.Name,
            m.StartDate,
            m.EndDate,
            m.Status)).ToList();
    }
}
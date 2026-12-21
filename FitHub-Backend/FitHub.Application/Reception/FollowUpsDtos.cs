namespace FitHub.Application.Reception;

public sealed record FollowUpItemDto(
    int CustomerRecordId,
    string FullName,
    string Phone,
    string? Email,
    bool HasAccount,
    string PackageName,
    DateOnly EndDate,
    int DaysLeftOrAgo,
    string Status);

public sealed record FollowUpSummaryDto(
    int ExpiringSoonCount,
    int RecentlyExpiredCount,
    int ExpiringSoonDays,
    int ExpiredDays,
    DateOnly Today);

public sealed record FollowUpListPageDto(
    IReadOnlyList<FollowUpItemDto> Items,
    int TotalCount,
    int Page,
    int PageSize,
    string Tab,
    int ExpiringSoonDays,
    int ExpiredDays,
    int ExpiringSoonCount,
    int RecentlyExpiredCount,
    DateOnly Today);

public interface IFollowUpsRepository
{
    Task<FollowUpSummaryDto> GetSummaryAsync(
        DateOnly today,
        int expiringSoonDays,
        int expiredDays,
        CancellationToken cancellationToken);

    Task<FollowUpListPageDto> GetPagedAsync(
        string tab,
        string? search,
        DateOnly today,
        int expiringSoonDays,
        int expiredDays,
        int page,
        int pageSize,
        CancellationToken cancellationToken);
}

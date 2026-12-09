namespace FitHub.Application.CustomerRecords;

public record CustomerSearchResultDto(
    int Id,
    string FullName,
    string Phone,
    string? Email,
    bool HasAccount);

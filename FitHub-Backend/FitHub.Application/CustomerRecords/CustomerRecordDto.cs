namespace FitHub.Application.CustomerRecords;

public record CustomerRecordDto(
    int Id,
    string FullName,
    string Phone,
    string? Email);

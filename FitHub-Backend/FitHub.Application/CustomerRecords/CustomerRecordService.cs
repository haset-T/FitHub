using FitHub.Application.Admin;
using FitHub.Domain.Entities;

namespace FitHub.Application.CustomerRecords;

public enum CreateCustomerRecordStatus
{
    Created,
    InvalidPhone,
    PhoneTaken
}

public record CreateCustomerRecordResult(
    CreateCustomerRecordStatus Status,
    CustomerRecordDto? Customer = null);

public class CustomerRecordService(
    ICustomerRecordRepository repository,
    IAuditLogger auditLogger)
{
    public async Task<CreateCustomerRecordResult> CreateAsync(
        CreateCustomerRecordRequest request,
        CancellationToken cancellationToken,
        AuditActor? actor = null)
    {
        var normalizedPhone = NormalizeEthiopianPhone(request.Phone);
        if (normalizedPhone is null)
        {
            return new(CreateCustomerRecordStatus.InvalidPhone);
        }

        if (await repository.PhoneExistsAsync(normalizedPhone, cancellationToken))
        {
            return new(CreateCustomerRecordStatus.PhoneTaken);
        }

        var fullName = request.FullName.Trim();
        var customer = new CustomerRecord
        {
            FullName = fullName,
            Phone = normalizedPhone,
            Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim(),
            UserId = null
        };

        var auditLog = actor is null
            ? null
            : auditLogger.CreateEntry(
                actor,
                action: "RegisterCustomer",
                targetType: "Customer",
                targetId: string.Empty,
                targetLabel: fullName,
                details: fullName);

        if (!await repository.AddAsync(customer, cancellationToken, auditLog))
        {
            return new(CreateCustomerRecordStatus.PhoneTaken);
        }

        return new(
            CreateCustomerRecordStatus.Created,
            new CustomerRecordDto(customer.Id, customer.FullName, customer.Phone, customer.Email));
    }

    public static string? NormalizeEthiopianPhone(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return null;
        }

        var cleaned = new string(input
            .Where(c => c is not (' ' or '-' or '(' or ')'))
            .ToArray());

        string localNineDigits;
        if (cleaned.StartsWith("+251", StringComparison.Ordinal))
        {
            localNineDigits = cleaned[4..];
        }
        else if (cleaned.StartsWith("251", StringComparison.Ordinal))
        {
            localNineDigits = cleaned[3..];
        }
        else if (cleaned.StartsWith('0'))
        {
            localNineDigits = cleaned[1..];
        }
        else
        {
            return null;
        }

        if (localNineDigits.Length != 9 ||
            (localNineDigits[0] != '9' && localNineDigits[0] != '7') ||
            !localNineDigits.All(char.IsAsciiDigit))
        {
            return null;
        }

        return $"+251{localNineDigits}";
    }

    public async Task<IReadOnlyList<CustomerSearchResultDto>?> SearchByPhoneAsync(
        string? phone,
        CancellationToken cancellationToken)
    {
        var digits = NormalizePhoneSearchDigits(phone);
        if (digits is null)
        {
            return null;
        }

        var customers = await repository.SearchByPhoneAsync(digits, cancellationToken);

        return customers.Select(c => new CustomerSearchResultDto(
            c.Id,
            c.FullName,
            c.Phone,
            c.Email,
            c.UserId is not null)).ToList();
    }

    public async Task<IReadOnlyList<CustomerSearchResultDto>> SearchByNameAsync(
        string name,
        CancellationToken cancellationToken)
    {
        var customers = await repository.SearchByNameAsync(name.Trim(), cancellationToken);

        return customers.Select(c => new CustomerSearchResultDto(
            c.Id,
            c.FullName,
            c.Phone,
            c.Email,
            c.UserId is not null)).ToList();
    }

    private static string? NormalizePhoneSearchDigits(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return null;
        }

        var cleaned = new string(input
            .Where(c => c is not (' ' or '-' or '(' or ')'))
            .ToArray());

        string digits;
        if (cleaned.StartsWith("+251", StringComparison.Ordinal))
        {
            digits = cleaned[4..];
        }
        else if (cleaned.StartsWith("251", StringComparison.Ordinal))
        {
            digits = cleaned[3..];
        }
        else if (cleaned.StartsWith('0'))
        {
            digits = cleaned[1..];
        }
        else
        {
            digits = cleaned;
        }

        if (digits.Length < 4 || !digits.All(char.IsAsciiDigit))
        {
            return null;
        }

        return digits;
    }
}

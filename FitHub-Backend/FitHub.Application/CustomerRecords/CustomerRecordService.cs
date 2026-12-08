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

public class CustomerRecordService(ICustomerRecordRepository repository)
{
    public async Task<CreateCustomerRecordResult> CreateAsync(
        CreateCustomerRecordRequest request,
        CancellationToken cancellationToken)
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

        var customer = new CustomerRecord
        {
            FullName = request.FullName.Trim(),
            Phone = normalizedPhone,
            Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim(),
            UserId = null
        };

        if (!await repository.AddAsync(customer, cancellationToken))
        {
            return new(CreateCustomerRecordStatus.PhoneTaken);
        }

        return new(
            CreateCustomerRecordStatus.Created,
            new CustomerRecordDto(customer.Id, customer.FullName, customer.Phone, customer.Email));
    }

    private static string? NormalizeEthiopianPhone(string input)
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
}

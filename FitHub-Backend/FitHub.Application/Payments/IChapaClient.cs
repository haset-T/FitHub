namespace FitHub.Application.Payments;

public record ChapaInitializeRequest(
    decimal Amount,
    string Currency,
    string Email,
    string FirstName,
    string LastName,
    string TxRef,
    string ReturnUrl);

public record ChapaInitializeResult(
    bool IsSuccess,
    string? CheckoutUrl = null,
    string? ErrorMessage = null);

public record ChapaVerifyResult(
    bool IsSuccess,
    bool IsPaid = false,
    bool IsFailedOrCancelled = false,
    decimal? Amount = null,
    string? Currency = null,
    string? ErrorMessage = null);

public interface IChapaClient
{
    Task<ChapaInitializeResult> InitializeAsync(
        ChapaInitializeRequest request,
        CancellationToken cancellationToken);

    Task<ChapaVerifyResult> VerifyAsync(
        string txRef,
        CancellationToken cancellationToken);
}

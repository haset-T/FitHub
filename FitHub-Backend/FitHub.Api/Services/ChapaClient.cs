using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FitHub.Application.Payments;

namespace FitHub.Api.Services;

public class ChapaClient(HttpClient httpClient, IConfiguration configuration) : IChapaClient
{
    private const string InitializeUrl = "https://api.chapa.co/v1/transaction/initialize";
    private const string VerifyUrlBase = "https://api.chapa.co/v1/transaction/verify/";

    public async Task<ChapaInitializeResult> InitializeAsync(
        ChapaInitializeRequest request,
        CancellationToken cancellationToken)
    {
        var secretKey = configuration["Chapa:SecretKey"];
        if (string.IsNullOrWhiteSpace(secretKey))
        {
            return new(false, ErrorMessage: "Online payment is currently unavailable.");
        }

        using var message = new HttpRequestMessage(HttpMethod.Post, InitializeUrl);
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", secretKey);
        message.Content = JsonContent.Create(new
        {
            amount = request.Amount,
            currency = request.Currency,
            email = request.Email,
            first_name = request.FirstName,
            last_name = request.LastName,
            tx_ref = request.TxRef,
            return_url = request.ReturnUrl
        });

        try
        {
            using var response = await httpClient.SendAsync(message, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return new(false, ErrorMessage: "Could not start payment with Chapa. Please try again.");
            }

            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            var status = root.TryGetProperty("status", out var statusEl) ? statusEl.GetString() : null;
            if (!string.Equals(status, "success", StringComparison.OrdinalIgnoreCase))
            {
                return new(false, ErrorMessage: "Could not start payment with Chapa. Please try again.");
            }

            if (root.TryGetProperty("data", out var dataEl) &&
                dataEl.TryGetProperty("checkout_url", out var urlEl) &&
                urlEl.GetString() is { Length: > 0 } checkoutUrl)
            {
                return new(true, CheckoutUrl: checkoutUrl);
            }

            return new(false, ErrorMessage: "Could not start payment with Chapa. Please try again.");
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return new(false, ErrorMessage: "Unable to reach payment provider. Please try again.");
        }
    }

    public async Task<ChapaVerifyResult> VerifyAsync(
        string txRef,
        CancellationToken cancellationToken)
    {
        var secretKey = configuration["Chapa:SecretKey"];
        if (string.IsNullOrWhiteSpace(secretKey))
        {
            return new(false, ErrorMessage: "Online payment is currently unavailable.");
        }

        using var message = new HttpRequestMessage(HttpMethod.Get, $"{VerifyUrlBase}{Uri.EscapeDataString(txRef)}");
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", secretKey);

        try
        {
            using var response = await httpClient.SendAsync(message, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return new(false, ErrorMessage: "Could not verify payment status. Please try again.");
            }

            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;

            if (!root.TryGetProperty("data", out var dataEl) || dataEl.ValueKind != JsonValueKind.Object)
            {
                return new(false, ErrorMessage: "Could not verify payment status. Please try again.");
            }

            var dataStatus = dataEl.TryGetProperty("status", out var statusEl)
                ? statusEl.GetString()
                : null;

            if (string.Equals(dataStatus, "success", StringComparison.OrdinalIgnoreCase))
            {
                decimal? amount = null;
                if (dataEl.TryGetProperty("amount", out var amountEl))
                {
                    if (amountEl.ValueKind == JsonValueKind.Number && amountEl.TryGetDecimal(out var dec))
                    {
                        amount = dec;
                    }
                    else if (amountEl.ValueKind == JsonValueKind.String &&
                             decimal.TryParse(amountEl.GetString(), System.Globalization.NumberStyles.Any,
                                 System.Globalization.CultureInfo.InvariantCulture, out var parsed))
                    {
                        amount = parsed;
                    }
                }

                var currency = dataEl.TryGetProperty("currency", out var currEl) ? currEl.GetString() : null;
                return new(true, IsPaid: true, Amount: amount, Currency: currency);
            }

            if (string.Equals(dataStatus, "failed", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(dataStatus, "cancelled", StringComparison.OrdinalIgnoreCase))
            {
                return new(true, IsFailedOrCancelled: true);
            }

            // Still pending or unknown non-terminal state
            return new(true);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return new(false, ErrorMessage: "Unable to reach payment provider. Please try again.");
        }
    }
}

using System.Globalization;
using FitHub.Application.DiscountOffers;
using FitHub.Domain.Entities;

namespace FitHub.Application.Payments;

public enum InitializePaymentStatus
{
    Success,
    CustomerRecordNotFound,
    InvalidSelection,
    PackageNotFound,
    PackageInactive,
    StartDateInPast,
    OverlappingMembership,
    DailyPassUnavailable,
    InvalidDailyPassDates,
    DuplicateDailyPass,
    ChapaError
}

public record InitializePaymentResult(
    InitializePaymentStatus Status,
    InitializeOnlinePaymentResponse? Response = null,
    string? ErrorMessage = null);

public class OnlinePaymentService(
    IOnlinePaymentRepository repository,
    IDiscountOfferRepository discountOfferRepository,
    IChapaClient chapaClient)
{
    public async Task<InitializePaymentResult> InitializeAsync(
        InitializeOnlinePaymentRequest request,
        string userId,
        string? userEmail,
        string frontendBaseUrl,
        CancellationToken cancellationToken)
    {
        var customer = await repository.GetCustomerByUserIdAsync(userId, cancellationToken);
        if (customer is null)
        {
            return new(
                InitializePaymentStatus.CustomerRecordNotFound,
                ErrorMessage: "Customer profile not found. Please contact the desk.");
        }

        var hasMembership = request.MembershipPackageId.HasValue;
        var hasDailyPass = request.DailyPassDates is { Count: > 0 };

        if (hasMembership == hasDailyPass)
        {
            return new(
                InitializePaymentStatus.InvalidSelection,
                ErrorMessage: "Choose either a membership package or daily pass dates.");
        }

        var today = DiscountOfferService.TodayEthiopia();
        PaymentItem item;
        decimal totalAmount;
        decimal? originalPrice = null;
        decimal? discountPercentage = null;
        decimal? finalPrice = null;
        string? discountOfferName = null;
        string? discountMessage = null;

        if (hasMembership)
        {
            var package = await repository.GetPackageByIdAsync(request.MembershipPackageId!.Value, cancellationToken);
            if (package is null)
            {
                return new(InitializePaymentStatus.PackageNotFound, ErrorMessage: "Membership package not found.");
            }

            if (!package.IsActive)
            {
                return new(InitializePaymentStatus.PackageInactive, ErrorMessage: "Membership package is not active.");
            }

            var startDate = request.StartDate ?? today;
            if (startDate < today)
            {
                return new(InitializePaymentStatus.StartDateInPast, ErrorMessage: "Start date cannot be in the past.");
            }
            if (startDate > today.AddDays(30))
            {
                return new(InitializePaymentStatus.InvalidSelection, ErrorMessage: "Start date cannot be more than 30 days from today.");
            }

            var endDate = startDate.AddMonths(package.DurationInMonths).AddDays(-1);
            if (await repository.HasActiveOrOverlappingMembershipAsync(
                customer.Id, startDate, endDate, cancellationToken))
            {
                return new(
                    InitializePaymentStatus.OverlappingMembership,
                    ErrorMessage: "You already have an active or overlapping membership.");
            }

            totalAmount = package.Price;
            item = new PaymentItem
            {
                ItemType = PaymentItemType.Membership,
                MembershipPackageId = package.Id,
                StartDate = startDate,
                UnitPrice = package.Price,
                Quantity = 1,
                LineTotal = package.Price
            };

            var runningOffer = await discountOfferRepository.GetRunningOfferForPackageAsync(
                package.Id, today, cancellationToken);
            if (runningOffer is not null)
            {
                if (!DiscountOfferService.IsStartDateInDiscountWindow(startDate, today))
                {
                    discountMessage = "This offer applies to memberships starting this month or next month. The regular price applies.";
                }
                else
                {
                    var offerPackage = runningOffer.Packages.First(p => p.MembershipPackageId == package.Id);
                    var discounted = DiscountOfferService.CalculateDiscountedPrice(package.Price, offerPackage.Percentage);
                    totalAmount = discounted;
                    originalPrice = package.Price;
                    discountPercentage = offerPackage.Percentage;
                    finalPrice = discounted;
                    discountOfferName = runningOffer.Name;

                    item.OriginalUnitPrice = package.Price;
                    item.DiscountPercentage = offerPackage.Percentage;
                    item.DiscountOfferId = runningOffer.Id;
                    item.UnitPrice = discounted;
                    item.LineTotal = discounted;
                }
            }
        }
        else
        {
            var dailyPrice = await repository.GetDailyPassPriceAsync(cancellationToken);
            if (dailyPrice is null || dailyPrice <= 0)
            {
                return new(
                    InitializePaymentStatus.DailyPassUnavailable,
                    ErrorMessage: "Daily pass is currently unavailable.");
            }

            var dates = request.DailyPassDates!;
            if (dates.Count > 7)
            {
                return new(
                    InitializePaymentStatus.InvalidDailyPassDates,
                    ErrorMessage: "You can buy at most 7 daily pass dates per purchase.");
            }

            if (dates.Distinct().Count() != dates.Count)
            {
                return new(
                    InitializePaymentStatus.InvalidDailyPassDates,
                    ErrorMessage: "Duplicate dates are not allowed.");
            }

            var maxDate = today.AddDays(6);
            if (dates.Any(d => d < today || d > maxDate))
            {
                return new(
                    InitializePaymentStatus.InvalidDailyPassDates,
                    ErrorMessage: "Daily pass dates must be between today and 6 days ahead.");
            }

            if (await repository.HasExistingDailyPassesAsync(customer.Id, dates, cancellationToken))
            {
                return new(
                    InitializePaymentStatus.DuplicateDailyPass,
                    ErrorMessage: "You already have a daily pass for one or more of the selected dates.");
            }

            foreach (var date in dates)
            {
                if (await repository.HasActiveOrOverlappingMembershipAsync(customer.Id, date, date, cancellationToken))
                {
                    return new(
                        InitializePaymentStatus.OverlappingMembership,
                        ErrorMessage: "One or more selected dates overlap with an active or scheduled membership.");
                }
            }

            totalAmount = dailyPrice.Value * dates.Count;
            var csv = string.Join(",", dates.OrderBy(d => d).Select(d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
            item = new PaymentItem
            {
                ItemType = PaymentItemType.DailyPass,
                DailyPassDatesCsv = csv,
                UnitPrice = dailyPrice.Value,
                Quantity = dates.Count,
                LineTotal = totalAmount
            };
        }

        var txRef = $"FH-{Guid.NewGuid():N}";
        var payment = new Payment
        {
            CustomerRecordId = customer.Id,
            AmountPaid = totalAmount,
            Currency = "ETB",
            PaymentMethod = PaymentMethod.Chapa,
            Status = PaymentStatus.Pending,
            TxRef = txRef,
            CreatedAtUtc = DateTime.UtcNow,
            Items = [item]
        };

        if (item.DiscountOfferId.HasValue)
        {
            var reserved = await repository.TryAddPendingDiscountedPaymentAsync(
                payment, item.DiscountOfferId.Value, cancellationToken);

            if (!reserved)
            {
                var regularPrice = item.OriginalUnitPrice!.Value;
                totalAmount = regularPrice;
                payment.AmountPaid = regularPrice;
                item.UnitPrice = regularPrice;
                item.LineTotal = regularPrice;
                item.OriginalUnitPrice = null;
                item.DiscountPercentage = null;
                item.DiscountOfferId = null;

                originalPrice = null;
                discountPercentage = null;
                finalPrice = null;
                discountOfferName = null;
                discountMessage = "You already used this offer. The regular price applies.";

                await repository.AddPendingPaymentAsync(payment, cancellationToken);
            }
        }
        else
        {
            await repository.AddPendingPaymentAsync(payment, cancellationToken);
        }

        var (firstName, lastName) = SplitName(customer.FullName);
        var email = !string.IsNullOrWhiteSpace(customer.Email)
            ? customer.Email
            : (!string.IsNullOrWhiteSpace(userEmail) ? userEmail : "customer@fithub.local");

        var returnUrl = $"{frontendBaseUrl.TrimEnd('/')}/payment-result?tx_ref={Uri.EscapeDataString(txRef)}";

        var chapaResult = await chapaClient.InitializeAsync(
            new ChapaInitializeRequest(
                totalAmount,
                "ETB",
                email,
                firstName,
                lastName,
                txRef,
                returnUrl),
            cancellationToken);

        if (!chapaResult.IsSuccess || string.IsNullOrWhiteSpace(chapaResult.CheckoutUrl))
        {
            await repository.MarkFailedIfPendingAsync(payment.Id, cancellationToken);
            return new(
                InitializePaymentStatus.ChapaError,
                ErrorMessage: chapaResult.ErrorMessage ?? "Could not start payment. Please try again.");
        }

        return new(
            InitializePaymentStatus.Success,
            new InitializeOnlinePaymentResponse(
                chapaResult.CheckoutUrl,
                txRef,
                originalPrice,
                discountPercentage,
                finalPrice,
                discountOfferName,
                discountMessage));
    }

    public async Task<VerifyOnlinePaymentResponse?> VerifyAsync(
        string txRef,
        string userId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(txRef))
        {
            return null;
        }

        var customer = await repository.GetCustomerByUserIdAsync(userId, cancellationToken);
        if (customer is null)
        {
            return new VerifyOnlinePaymentResponse(
                "Error",
                "Customer profile not found. Please contact the desk.");
        }

        var payment = await repository.GetPaymentByTxRefForCustomerAsync(txRef.Trim(), customer.Id, cancellationToken);
        if (payment is null)
        {
            return null;
        }

        if (payment.Status == PaymentStatus.Paid)
        {
            return new VerifyOnlinePaymentResponse(
                "Paid",
                "Payment verified and completed.",
                payment.AmountPaid,
                payment.Currency);
        }

        if (payment.Status == PaymentStatus.PaidNeedsReview)
        {
            return new VerifyOnlinePaymentResponse(
                "PaidNeedsReview",
                "Your payment was received, but we could not activate your purchase automatically. Please contact the desk.",
                payment.AmountPaid,
                payment.Currency);
        }

        if (payment.Status == PaymentStatus.Failed)
        {
            return new VerifyOnlinePaymentResponse(
                "Failed",
                "This payment was not completed.");
        }

        var chapaResult = await chapaClient.VerifyAsync(payment.TxRef!, cancellationToken);
        if (!chapaResult.IsSuccess)
        {
            return new VerifyOnlinePaymentResponse(
                "Error",
                chapaResult.ErrorMessage ?? "Could not verify payment right now. Please try again.");
        }

        if (chapaResult.IsFailedOrCancelled)
        {
            await repository.MarkFailedIfPendingAsync(payment.Id, cancellationToken);
            return new VerifyOnlinePaymentResponse(
                "Failed",
                "Payment was cancelled or failed.");
        }

        if (!chapaResult.IsPaid)
        {
            return new VerifyOnlinePaymentResponse(
                "Pending",
                "Payment is still pending. Please wait a moment and try again.");
        }

        if (chapaResult.Amount != payment.AmountPaid ||
            !string.Equals(chapaResult.Currency, payment.Currency, StringComparison.OrdinalIgnoreCase))
        {
            return new VerifyOnlinePaymentResponse(
                "Failed",
                "Payment verification failed due to an amount or currency mismatch. Please contact the desk.");
        }

        var atomicResult = await repository.CompletePaymentAtomicallyAsync(
            payment.Id,
            DateTime.UtcNow,
            DiscountOfferService.TodayEthiopia(),
            cancellationToken);

        return atomicResult switch
        {
            AtomicCompleteStatus.Completed or AtomicCompleteStatus.AlreadyProcessed =>
                new VerifyOnlinePaymentResponse(
                    "Paid",
                    "Payment verified and completed.",
                    payment.AmountPaid,
                    payment.Currency),
            AtomicCompleteStatus.PaidNeedsReview =>
                new VerifyOnlinePaymentResponse(
                    "PaidNeedsReview",
                    "Your payment was received, but we could not activate your purchase automatically. Please contact the desk.",
                    payment.AmountPaid,
                    payment.Currency),
            _ => new VerifyOnlinePaymentResponse("Error", "Unexpected payment verification state.")
        };
    }

    private static (string FirstName, string LastName) SplitName(string fullName)
    {
        var parts = fullName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length switch
        {
            0 => ("FitHub", "Customer"),
            1 => (parts[0], "Customer"),
            _ => (parts[0], string.Join(' ', parts.Skip(1)))
        };
    }
}

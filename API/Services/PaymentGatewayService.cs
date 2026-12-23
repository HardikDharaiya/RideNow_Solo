using System;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Repositories.Interfaces;
using Repositories.Models;

namespace API.Services
{
    public class PaymentGatewayService : IPaymentGatewayService
    {
        #region Variable Declaration

        private static readonly Regex UpiRegex = new Regex(@"^[\w.\-]+@[\w.\-]+$", RegexOptions.Compiled);
        private static readonly Regex ExpiryRegex = new Regex(@"^(0[1-9]|1[0-2])\/(\d{2})$", RegexOptions.Compiled);
        private static readonly Regex CvvRegex = new Regex(@"^\d{3,4}$", RegexOptions.Compiled);

        private readonly IPaymentRepository _paymentRepository;
        private readonly IBookingRepository _bookingRepository;
        private readonly IAvailabilityService _availabilityService;
        private readonly IMessageQueueRepository? _messageQueueRepository;

        #endregion

        #region Common

        public PaymentGatewayService(
            IPaymentRepository paymentRepository,
            IBookingRepository bookingRepository,
            IAvailabilityService availabilityService,
            IMessageQueueRepository? messageQueueRepository = null)
        {
            _paymentRepository = paymentRepository;
            _bookingRepository = bookingRepository;
            _availabilityService = availabilityService;
            _messageQueueRepository = messageQueueRepository;
        }

        #endregion

        #region Functions

        public async Task<Payment> ProcessBookingPaymentAsync(
            int userId,
            string userRole,
            PaymentProcessRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.IdempotencyKey))
            {
                throw new BusinessRuleException(MessageConstants.ValidationSummaryError, 400);
            }

            var existingByIdemp = await _paymentRepository.GetByIdempotencyKeyAsync(request.IdempotencyKey);
            if (existingByIdemp != null)
            {
                return existingByIdemp;
            }

            int? filterUserId = string.Equals(userRole, "Admin", StringComparison.OrdinalIgnoreCase) ? null : userId;
            var booking = await _bookingRepository.GetByIdAsync(request.BookingId, filterUserId);
            if (booking == null)
            {
                throw new NotFoundException(MessageConstants.BookingNotFound);
            }

            if (string.Equals(booking.CStatus, "Confirmed", StringComparison.OrdinalIgnoreCase))
            {
                var existingReceipt = await _paymentRepository.GetReceiptByBookingIdAsync(booking.CBookingId, filterUserId);
                if (existingReceipt != null && existingReceipt.CPaymentId > 0)
                {
                    return existingReceipt;
                }
            }

            var gateway = NormalizeGatewayName(request.Gateway);
            var (maskedDetail, gatewayToken) = ValidateAndTokenizeInstrument(gateway, request);

            var cgst = Math.Round(booking.CGstAmount / 2.0m, 2);
            var sgst = booking.CGstAmount - cgst;
            var invoiceNumber = $"INV-RN-{DateTime.UtcNow:yyyyMM}-{booking.CBookingId:D5}";

            var paymentEntity = new Payment
            {
                CBookingId = booking.CBookingId,
                CIdempotencyKey = request.IdempotencyKey.Trim(),
                CInvoiceNumber = invoiceNumber,
                CGateway = gateway,
                CPaymentMethodDetail = maskedDetail,
                CGatewayToken = gatewayToken,
                CAmount = booking.CTotalAmount,
                CCgstAmount = cgst,
                CSgstAmount = sgst,
                CStatus = "Completed"
            };

            var savedReceipt = await _paymentRepository.RecordPaymentAndConfirmBookingAsync(paymentEntity);
            await _availabilityService.ReleaseCheckoutHoldAsync(booking.CVehicleId, booking.CPickupTimestamp, booking.CReturnTimestamp);

            await PublishPaymentEventSafeAsync(savedReceipt, booking.CUserId);

            return savedReceipt;
        }

        public async Task<Payment> GetReceiptByBookingIdAsync(int bookingId, int userId, string userRole)
        {
            int? filterUserId = string.Equals(userRole, "Admin", StringComparison.OrdinalIgnoreCase) ? null : userId;
            var receipt = await _paymentRepository.GetReceiptByBookingIdAsync(bookingId, filterUserId);
            if (receipt == null)
            {
                throw new NotFoundException(MessageConstants.BookingNotFound);
            }

            return receipt;
        }

        public async Task<bool> RefundBookingPaymentAsync(int bookingId)
        {
            return await _paymentRepository.MarkRefundedAsync(bookingId);
        }

        public bool ValidateLuhnChecksum(string cardNumber)
        {
            if (string.IsNullOrWhiteSpace(cardNumber))
            {
                return false;
            }

            var digitsOnly = Regex.Replace(cardNumber, @"\D", string.Empty);
            if (digitsOnly.Length < 13 || digitsOnly.Length > 19)
            {
                return false;
            }

            var sum = 0;
            var shouldDouble = false;

            for (var i = digitsOnly.Length - 1; i >= 0; i--)
            {
                var digit = digitsOnly[i] - '0';
                if (shouldDouble)
                {
                    digit *= 2;
                    if (digit > 9)
                    {
                        digit -= 9;
                    }
                }

                sum += digit;
                shouldDouble = !shouldDouble;
            }

            return (sum % 10) == 0;
        }

        public string DetectCardBrand(string cardNumber)
        {
            var digits = Regex.Replace(cardNumber ?? string.Empty, @"\D", string.Empty);
            if (digits.StartsWith("4", StringComparison.Ordinal))
            {
                return "Visa";
            }
            if (digits.StartsWith("5", StringComparison.Ordinal) || digits.StartsWith("2", StringComparison.Ordinal))
            {
                return "Mastercard";
            }
            if (digits.StartsWith("60", StringComparison.Ordinal)
                || digits.StartsWith("65", StringComparison.Ordinal)
                || digits.StartsWith("81", StringComparison.Ordinal)
                || digits.StartsWith("82", StringComparison.Ordinal))
            {
                return "RuPay";
            }

            return "Card";
        }

        private (string MaskedDetail, string GatewayToken) ValidateAndTokenizeInstrument(
            string gateway,
            PaymentProcessRequest request)
        {
            var randSuffix = Guid.NewGuid().ToString("N").Substring(0, 10).ToUpperInvariant();

            if (gateway == "UPI")
            {
                var upi = request.UpiId?.Trim() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(upi) || !UpiRegex.IsMatch(upi))
                {
                    throw new BusinessRuleException(MessageConstants.PaymentUpiFormat, 400);
                }

                return (upi.ToLowerInvariant(), $"TOK-UPI-{randSuffix}");
            }

            if (gateway == "Card")
            {
                var rawCard = request.CardNumber?.Trim() ?? string.Empty;
                if (!ValidateLuhnChecksum(rawCard))
                {
                    throw new BusinessRuleException(MessageConstants.PaymentCardNumberFormat, 400);
                }

                var rawExpiry = request.CardExpiry?.Trim() ?? string.Empty;
                var expMatch = ExpiryRegex.Match(rawExpiry);
                if (!expMatch.Success)
                {
                    throw new BusinessRuleException(MessageConstants.PaymentCardExpiryFormat, 400);
                }

                var expMonth = int.Parse(expMatch.Groups[1].Value, CultureInfo.InvariantCulture);
                var expYear = 2000 + int.Parse(expMatch.Groups[2].Value, CultureInfo.InvariantCulture);
                var lastDayOfExpMonth = new DateTime(expYear, expMonth, DateTime.DaysInMonth(expYear, expMonth), 23, 59, 59, DateTimeKind.Utc);
                if (lastDayOfExpMonth < DateTime.UtcNow)
                {
                    throw new BusinessRuleException(MessageConstants.PaymentCardExpiryFormat, 400);
                }

                var rawCvv = request.CardCvv?.Trim() ?? string.Empty;
                if (!CvvRegex.IsMatch(rawCvv))
                {
                    throw new BusinessRuleException(MessageConstants.PaymentCvvFormat, 400);
                }

                var digits = Regex.Replace(rawCard, @"\D", string.Empty);
                var lastFour = digits.Substring(digits.Length - 4);
                var brand = DetectCardBrand(digits);

                return ($"{brand} \u2022\u2022\u2022\u2022 {lastFour}", $"TOK-CARD-{randSuffix}");
            }

            return ("RideNow Mobility Wallet", $"TOK-WALLET-{randSuffix}");
        }

        private static string NormalizeGatewayName(string? rawGateway)
        {
            if (string.IsNullOrWhiteSpace(rawGateway))
            {
                return "UPI";
            }

            return rawGateway.Trim().ToUpperInvariant() switch
            {
                "CARD" => "Card",
                "WALLET" => "Wallet",
                _ => "UPI"
            };
        }

        private async Task PublishPaymentEventSafeAsync(Payment receipt, int userId)
        {
            if (_messageQueueRepository == null)
            {
                return;
            }

            try
            {
                await _messageQueueRepository.PublishEventAsync("payment.completed", new
                {
                    paymentId = receipt.CPaymentId,
                    bookingId = receipt.CBookingId,
                    bookingReference = receipt.BookingReference,
                    invoiceNumber = receipt.CInvoiceNumber,
                    userId = userId,
                    gateway = receipt.CGateway,
                    amount = receipt.CAmount,
                    cgst = receipt.CCgstAmount,
                    sgst = receipt.CSgstAmount
                });
            }
            catch
            {
            }
        }

        #endregion
    }
}
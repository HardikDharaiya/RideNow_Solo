using System;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Repositories.Interfaces;
using Repositories.Models;

namespace API.Services
{
    public class BookingService : IBookingService
    {
        #region Variable Declaration

        private const int MaxBookingAttemptsPerHour = 15;

        private static readonly Regex UpiRegex = new Regex(@"^[\w.\-]+@[\w.\-]+$", RegexOptions.Compiled);
        private static readonly Regex ExpiryRegex = new Regex(@"^(0[1-9]|1[0-2])\/(\d{2})$", RegexOptions.Compiled);
        private static readonly Regex CvvRegex = new Regex(@"^\d{3,4}$", RegexOptions.Compiled);

        private readonly IBookingRepository _bookingRepository;
        private readonly IUserRepository _userRepository;
        private readonly IVehicleRepository _vehicleRepository;
        private readonly IPolicyRepository _policyRepository;
        private readonly IPricingService _pricingService;
        private readonly IAvailabilityService _availabilityService;
        private readonly ICacheRepository? _cacheRepository;
        private readonly IMessageQueueRepository? _messageQueueRepository;
        private readonly IPaymentGatewayService? _paymentGatewayService;

        #endregion

        #region Common

        public BookingService(
            IBookingRepository bookingRepository,
            IUserRepository userRepository,
            IVehicleRepository vehicleRepository,
            IPolicyRepository policyRepository,
            IPricingService pricingService,
            IAvailabilityService availabilityService,
            ICacheRepository? cacheRepository = null,
            IMessageQueueRepository? messageQueueRepository = null,
            IPaymentGatewayService? paymentGatewayService = null)
        {
            _bookingRepository = bookingRepository;
            _userRepository = userRepository;
            _vehicleRepository = vehicleRepository;
            _policyRepository = policyRepository;
            _pricingService = pricingService;
            _availabilityService = availabilityService;
            _cacheRepository = cacheRepository;
            _messageQueueRepository = messageQueueRepository;
            _paymentGatewayService = paymentGatewayService;
        }

        #endregion

        #region Functions

        public async Task<Booking> CreateBookingAsync(int userId, BookingCreateRequest request)
        {
            var safePickup = request.PickupTimestamp.Kind == DateTimeKind.Utc
                ? request.PickupTimestamp
                : request.PickupTimestamp.ToUniversalTime();
            var safeReturn = request.ReturnTimestamp.Kind == DateTimeKind.Utc
                ? request.ReturnTimestamp
                : request.ReturnTimestamp.ToUniversalTime();

            if (safeReturn <= safePickup)
            {
                throw new BusinessRuleException(MessageConstants.BookingDatesOutOfOrder, 400);
            }

            if (safePickup < DateTime.UtcNow.AddMinutes(-10))
            {
                throw new BusinessRuleException(MessageConstants.BookingPickupInPast, 400);
            }

            if (_cacheRepository != null)
            {
                var rateKey = $"rate:booking:{userId}";
                var attempts = await _cacheRepository.IncrementRateCounterAsync(rateKey, TimeSpan.FromHours(1));
                if (attempts > MaxBookingAttemptsPerHour)
                {
                    throw new BusinessRuleException(MessageConstants.BookingHourlyRateLimit, 429);
                }
            }

            await ValidateDriverEligibilityAsync(userId, safePickup, safeReturn);
            await _availabilityService.AcquireCheckoutHoldAsync(userId, request.VehicleId, safePickup, safeReturn);

            await _pricingService.CalculatePriceQuoteAsync(new PriceQuoteRequest
            {
                VehicleId = request.VehicleId,
                PickupTimestamp = safePickup,
                ReturnTimestamp = safeReturn,
                RentalType = request.RentalType,
                PromoCode = request.PromoCode,
                ExtrasAmount = request.ExtrasAmount
            });

            var createdBooking = await _bookingRepository.CreateBookingAsync(userId, request);

            if (_cacheRepository != null)
            {
                await _cacheRepository.IncrementVehicleBookingScoreAsync(request.VehicleId);
            }

            await PublishEventSafeAsync("booking.created", new
            {
                bookingId = createdBooking.CBookingId,
                bookingReference = createdBooking.CBookingReference,
                userId = userId,
                vehicleId = createdBooking.CVehicleId,
                totalAmount = createdBooking.CTotalAmount,
                pickupTimestamp = createdBooking.CPickupTimestamp,
                returnTimestamp = createdBooking.CReturnTimestamp
            });

            return createdBooking;
        }

        public async Task<Booking> GetUserBookingByIdAsync(int bookingId, int userId, string userRole)
        {
            int? filterUserId = string.Equals(userRole, "Admin", StringComparison.OrdinalIgnoreCase) ? null : userId;
            var booking = await _bookingRepository.GetByIdAsync(bookingId, filterUserId);
            if (booking == null)
            {
                throw new NotFoundException(MessageConstants.BookingNotFound);
            }

            return booking;
        }

        public async Task<PagedResult<Booking>> GetUserBookingsPagedAsync(int userId, int page, int pageSize, string? statusFilter)
        {
            return await _bookingRepository.GetUserBookingsPagedAsync(userId, page, pageSize, statusFilter);
        }

        public async Task<PagedResult<Booking>> GetAdminBookingsPagedAsync(
            int page,
            int pageSize,
            string? search,
            string? statusFilter,
            int? locationId,
            string? sortField,
            string? sortDir)
        {
            return await _bookingRepository.GetAdminBookingsPagedAsync(page, pageSize, search, statusFilter, locationId, sortField, sortDir);
        }

        public async Task<(decimal CancellationFee, decimal RefundAmount)> CancelBookingAsync(
            int bookingId,
            int userId,
            string userRole,
            string reason)
        {
            int? filterUserId = string.Equals(userRole, "Admin", StringComparison.OrdinalIgnoreCase) ? null : userId;
            var existing = await _bookingRepository.GetByIdAsync(bookingId, filterUserId);
            if (existing == null)
            {
                throw new NotFoundException(MessageConstants.BookingNotFound);
            }

            var result = await _bookingRepository.CancelBookingAsync(bookingId, existing.CUserId, reason);
            await _availabilityService.ReleaseCheckoutHoldAsync(existing.CVehicleId, existing.CPickupTimestamp, existing.CReturnTimestamp);

            if (string.Equals(existing.CStatus, "Active", StringComparison.OrdinalIgnoreCase))
            {
                await _vehicleRepository.UpdateStatusAsync(existing.CVehicleId, "Available");
            }

            await PublishEventSafeAsync("booking.cancelled", new
            {
                bookingId = existing.CBookingId,
                bookingReference = existing.CBookingReference,
                userId = existing.CUserId,
                cancellationFee = result.CancellationFee,
                refundAmount = result.RefundAmount,
                reason = reason
            });

            return result;
        }

        public async Task<Booking> ExtendBookingAsync(int bookingId, int userId, BookingExtendRequest request)
        {
            var (gateway, maskedDetail, gatewayToken) = ValidateExtensionPaymentInstrument(request);

            var existing = await _bookingRepository.GetByIdAsync(bookingId, userId);
            if (existing == null)
            {
                throw new NotFoundException(MessageConstants.BookingNotFound);
            }

            var newReturnUtc = request.NewReturnTimestamp.Kind == DateTimeKind.Utc
                ? request.NewReturnTimestamp
                : request.NewReturnTimestamp.ToUniversalTime();

            if (newReturnUtc <= existing.CReturnTimestamp)
            {
                throw new BusinessRuleException(MessageConstants.BookingDatesOutOfOrder, 400);
            }

            await ValidateDriverEligibilityAsync(userId, existing.CPickupTimestamp, newReturnUtc);
            await _availabilityService.EnsureVehicleAvailableAsync(
                existing.CVehicleId,
                existing.CPickupTimestamp,
                newReturnUtc,
                existing.CBookingId);

            var newQuote = await _pricingService.CalculatePriceQuoteAsync(new PriceQuoteRequest
            {
                VehicleId = existing.CVehicleId,
                PickupTimestamp = existing.CPickupTimestamp,
                ReturnTimestamp = newReturnUtc,
                RentalType = existing.CRentalType,
                PromoCode = null,
                ExtrasAmount = existing.CExtrasAmount
            });

            var idempKey = string.IsNullOrWhiteSpace(request.IdempotencyKey)
                ? $"IDEMP-EXT-{bookingId}-{DateTime.UtcNow.Ticks}"
                : request.IdempotencyKey.Trim();

            var updatedBooking = await _bookingRepository.ExtendBookingAsync(
                bookingId,
                userId,
                newReturnUtc,
                newQuote.CBlockEnd,
                newQuote,
                idempKey,
                gateway,
                maskedDetail,
                gatewayToken);

            await PublishEventSafeAsync("payment.completed", new
            {
                bookingId = updatedBooking.CBookingId,
                bookingReference = updatedBooking.CBookingReference,
                invoiceNumber = $"INV-RN-{DateTime.UtcNow:yyyyMM}-{updatedBooking.CBookingId:D5}",
                userId = userId,
                gateway = gateway,
                amount = updatedBooking.CTotalAmount,
                cgst = newQuote.CCgstAmount,
                sgst = newQuote.CSgstAmount
            });

            return updatedBooking;
        }

        public async Task<bool> UpdateBookingStatusByAdminAsync(int bookingId, string newStatus)
        {
            var existing = await _bookingRepository.GetByIdAsync(bookingId, null);
            if (existing == null)
            {
                throw new NotFoundException(MessageConstants.BookingNotFound);
            }

            var updated = await _bookingRepository.UpdateStatusAsync(bookingId, newStatus);
            if (updated)
            {
                if (string.Equals(newStatus, "Active", StringComparison.OrdinalIgnoreCase))
                {
                    await _vehicleRepository.UpdateStatusAsync(existing.CVehicleId, "Rented");
                }
                else if (string.Equals(newStatus, "Completed", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(newStatus, "Cancelled", StringComparison.OrdinalIgnoreCase))
                {
                    await _vehicleRepository.UpdateStatusAsync(existing.CVehicleId, "Available");
                }
            }

            return updated;
        }

        private (string Gateway, string MaskedDetail, string GatewayToken) ValidateExtensionPaymentInstrument(BookingExtendRequest request)
        {
            var rawGw = (request.Gateway ?? "UPI").Trim().ToUpperInvariant();
            var gateway = rawGw switch
            {
                "CARD" => "Card",
                "WALLET" => "Wallet",
                _ => "UPI"
            };

            var randSuffix = Guid.NewGuid().ToString("N").Substring(0, 10).ToUpperInvariant();

            if (gateway == "UPI")
            {
                var upi = request.UpiId?.Trim() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(upi) || !UpiRegex.IsMatch(upi))
                {
                    throw new BusinessRuleException(MessageConstants.PaymentUpiFormat, 400);
                }

                return ("UPI", upi.ToLowerInvariant(), $"TOK-UPI-EXT-{randSuffix}");
            }

            if (gateway == "Card")
            {
                var rawCard = request.CardNumber?.Trim() ?? string.Empty;
                var isLuhnValid = _paymentGatewayService != null
                    ? _paymentGatewayService.ValidateLuhnChecksum(rawCard)
                    : ValidateLuhnFallback(rawCard);

                if (!isLuhnValid)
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
                var lastDay = new DateTime(expYear, expMonth, DateTime.DaysInMonth(expYear, expMonth), 23, 59, 59, DateTimeKind.Utc);
                if (lastDay < DateTime.UtcNow)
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
                var brand = _paymentGatewayService != null
                    ? _paymentGatewayService.DetectCardBrand(digits)
                    : (digits.StartsWith("4", StringComparison.Ordinal) ? "Visa" : "Card");

                return ("Card", $"{brand} \u2022\u2022\u2022\u2022 {lastFour}", $"TOK-CARD-EXT-{randSuffix}");
            }

            return ("Wallet", "RideNow Mobility Wallet", $"TOK-WALLET-EXT-{randSuffix}");
        }

        private static bool ValidateLuhnFallback(string cardNumber)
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

        private async Task ValidateDriverEligibilityAsync(int userId, DateTime pickupUtc, DateTime returnUtc)
        {
            var user = await _userRepository.GetByIdAsync(userId);
            if (user == null || !user.CIsActive)
            {
                throw new UnauthorizedAccessException(MessageConstants.UnauthorizedAccess);
            }

            var minAgeRaw = await _policyRepository.GetValueByKeyAsync("MIN_DRIVER_AGE");
            var minAge = int.TryParse(minAgeRaw, out var parsedAge) ? parsedAge : 21;

            if (user.CDateOfBirth.HasValue)
            {
                var ageAtPickup = pickupUtc.Year - user.CDateOfBirth.Value.Year;
                if (user.CDateOfBirth.Value.Date > pickupUtc.Date.AddYears(-ageAtPickup))
                {
                    ageAtPickup--;
                }

                if (ageAtPickup < minAge)
                {
                    throw new BusinessRuleException(MessageConstants.MinimumDriverAgeNotMet, 400);
                }
            }

            if (user.CLicenseExpiry.HasValue && user.CLicenseExpiry.Value.Date < returnUtc.Date)
            {
                throw new BusinessRuleException(MessageConstants.LicenseExpiredForTrip, 400);
            }
        }

        private async Task PublishEventSafeAsync(string routingKey, object payload)
        {
            if (_messageQueueRepository == null)
            {
                return;
            }

            try
            {
                await _messageQueueRepository.PublishEventAsync(routingKey, payload);
            }
            catch
            {
            }
        }

        #endregion
    }
}
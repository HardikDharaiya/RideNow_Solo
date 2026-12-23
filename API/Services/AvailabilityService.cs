using System;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Repositories.Interfaces;
using Repositories.Models;

namespace API.Services
{
    public class AvailabilityService : IAvailabilityService
    {
        #region Variable Declaration

        private readonly IBookingRepository _bookingRepository;
        private readonly IVehicleRepository _vehicleRepository;
        private readonly IPolicyRepository _policyRepository;
        private readonly ICacheRepository? _cacheRepository;
        private readonly int _holdMinutes;

        #endregion

        #region Common

        public AvailabilityService(
            IBookingRepository bookingRepository,
            IVehicleRepository vehicleRepository,
            IPolicyRepository policyRepository,
            IConfiguration configuration,
            ICacheRepository? cacheRepository = null)
        {
            _bookingRepository = bookingRepository;
            _vehicleRepository = vehicleRepository;
            _policyRepository = policyRepository;
            _cacheRepository = cacheRepository;
            _holdMinutes = configuration.GetValue<int>("Redis:BookingHoldMinutes", 10);
        }

        #endregion

        #region Functions

        public async Task<bool> EnsureVehicleAvailableAsync(
            int vehicleId,
            DateTime pickupUtc,
            DateTime returnUtc,
            int? excludeBookingId = null)
        {
            var safePickup = pickupUtc.Kind == DateTimeKind.Utc ? pickupUtc : pickupUtc.ToUniversalTime();
            var safeReturn = returnUtc.Kind == DateTimeKind.Utc ? returnUtc : returnUtc.ToUniversalTime();

            if (safeReturn <= safePickup)
            {
                throw new BusinessRuleException(MessageConstants.BookingDatesOutOfOrder, 400);
            }

            var vehicle = await _vehicleRepository.GetByIdAsync(vehicleId);
            if (vehicle == null || !vehicle.CIsActive)
            {
                throw new NotFoundException(MessageConstants.VehicleNotFound);
            }

            if (!string.Equals(vehicle.CStatus, "Available", StringComparison.OrdinalIgnoreCase) && excludeBookingId == null)
            {
                throw new BusinessRuleException(MessageConstants.BookingSlotUnavailable, 409);
            }

            var bufferMins = await GetBufferMinutesAsync();
            var blockEndUtc = safeReturn.AddMinutes(bufferMins);

            var isAvailableInDb = await _bookingRepository.IsVehicleAvailableAsync(
                vehicleId,
                safePickup,
                blockEndUtc,
                excludeBookingId);

            if (!isAvailableInDb)
            {
                throw new BusinessRuleException(MessageConstants.BookingSlotUnavailable, 409);
            }

            return true;
        }

        public async Task<(string SlotKey, DateTime ExpiresAtUtc)> AcquireCheckoutHoldAsync(
            int userId,
            int vehicleId,
            DateTime pickupUtc,
            DateTime returnUtc)
        {
            await EnsureVehicleAvailableAsync(vehicleId, pickupUtc, returnUtc, null);

            var slotKey = BuildSlotKey(pickupUtc, returnUtc);
            var ttl = TimeSpan.FromMinutes(_holdMinutes);
            var expiresAt = DateTime.UtcNow.Add(ttl);

            if (_cacheRepository != null)
            {
                var acquired = await _cacheRepository.AcquireBookingHoldAsync(vehicleId, slotKey, userId, ttl);
                if (!acquired)
                {
                    throw new BusinessRuleException(MessageConstants.BookingSlotHeldByAnother, 409);
                }
            }

            return (slotKey, expiresAt);
        }

        public async Task ReleaseCheckoutHoldAsync(int vehicleId, DateTime pickupUtc, DateTime returnUtc)
        {
            if (_cacheRepository == null)
            {
                return;
            }

            var slotKey = BuildSlotKey(pickupUtc, returnUtc);
            await _cacheRepository.ReleaseBookingHoldAsync(vehicleId, slotKey);
        }

        public string BuildSlotKey(DateTime pickupUtc, DateTime returnUtc)
        {
            var safePickup = pickupUtc.Kind == DateTimeKind.Utc ? pickupUtc : pickupUtc.ToUniversalTime();
            var safeReturn = returnUtc.Kind == DateTimeKind.Utc ? returnUtc : returnUtc.ToUniversalTime();
            return $"{safePickup:yyyyMMddHHmm}_{safeReturn:yyyyMMddHHmm}";
        }

        private async Task<int> GetBufferMinutesAsync()
        {
            var rawVal = await _policyRepository.GetValueByKeyAsync("BUFFER_MINUTES");
            if (int.TryParse(rawVal, out var parsed) && parsed >= 0)
            {
                return parsed;
            }

            return 60;
        }

        #endregion
    }
}
using System;
using System.Threading.Tasks;

namespace API.Services
{
    public interface IAvailabilityService
    {
        #region Functions

        Task<bool> EnsureVehicleAvailableAsync(int vehicleId, DateTime pickupUtc, DateTime returnUtc, int? excludeBookingId = null);

        Task<(string SlotKey, DateTime ExpiresAtUtc)> AcquireCheckoutHoldAsync(int userId, int vehicleId, DateTime pickupUtc, DateTime returnUtc);

        Task ReleaseCheckoutHoldAsync(int vehicleId, DateTime pickupUtc, DateTime returnUtc);

        string BuildSlotKey(DateTime pickupUtc, DateTime returnUtc);

        #endregion
    }
}
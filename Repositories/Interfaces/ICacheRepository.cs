using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Repositories.Models;

namespace Repositories.Interfaces
{
    public interface ICacheRepository
    {
        #region Functions

        Task<T?> GetAsync<T>(string key);

        Task SetAsync<T>(string key, T value, TimeSpan? ttl = null);

        Task RemoveAsync(string key);

        Task<bool> AcquireBookingHoldAsync(int vehicleId, string slotKey, int userId, TimeSpan ttl);

        Task<int?> GetBookingHoldOwnerAsync(int vehicleId, string slotKey);

        Task ReleaseBookingHoldAsync(int vehicleId, string slotKey);

        Task<long> IncrementRateCounterAsync(string key, TimeSpan window);

        Task IncrementVehicleBookingScoreAsync(int vehicleId);

        Task<List<int>> GetTopBookedVehicleIdsAsync(int count = 5);

        Task SetVehiclePositionAsync(Telemetry telemetry);

        Task<List<Telemetry>> GetAllVehiclePositionsAsync(IEnumerable<int> vehicleIds);

        #endregion
    }
}
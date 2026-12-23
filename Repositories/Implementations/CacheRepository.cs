using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Repositories.Interfaces;
using Repositories.Models;
using StackExchange.Redis;

namespace Repositories.Implementations
{
    public class CacheRepository : ICacheRepository
    {
        #region Variable Declaration

        private const string LeaderboardBookedVehiclesKey = "leaderboard:vehicles:booked";

        private readonly IConnectionMultiplexer _multiplexer;
        private readonly ILogger<CacheRepository> _logger;
        private readonly int _defaultTtlMinutes;

        #endregion

        #region Common

        public CacheRepository(
            IConnectionMultiplexer multiplexer,
            IConfiguration configuration,
            ILogger<CacheRepository> logger)
        {
            _multiplexer = multiplexer;
            _logger = logger;
            _defaultTtlMinutes = configuration.GetValue<int>("Redis:DefaultTtlMinutes", 5);
        }

        #endregion

        #region Functions

        public async Task<T?> GetAsync<T>(string key)
        {
            try
            {
                if (!_multiplexer.IsConnected)
                {
                    return default;
                }

                var db = _multiplexer.GetDatabase();
                var rawValue = await db.StringGetAsync(key);
                if (rawValue.IsNullOrEmpty)
                {
                    return default;
                }

                return JsonSerializer.Deserialize<T>(rawValue.ToString());
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Redis GetAsync fallback triggered for key {Key}.", key);
                return default;
            }
        }

        public async Task SetAsync<T>(string key, T value, TimeSpan? ttl = null)
        {
            try
            {
                if (!_multiplexer.IsConnected || value == null)
                {
                    return;
                }

                var db = _multiplexer.GetDatabase();
                var serialized = JsonSerializer.Serialize(value);
                var expiry = ttl ?? TimeSpan.FromMinutes(_defaultTtlMinutes);
                await db.StringSetAsync(key, serialized, expiry);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Redis SetAsync skipped for key {Key}.", key);
            }
        }

        public async Task RemoveAsync(string key)
        {
            try
            {
                if (!_multiplexer.IsConnected)
                {
                    return;
                }

                var db = _multiplexer.GetDatabase();
                await db.KeyDeleteAsync(key);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Redis RemoveAsync skipped for key {Key}.", key);
            }
        }

        public async Task<bool> AcquireBookingHoldAsync(int vehicleId, string slotKey, int userId, TimeSpan ttl)
        {
            var holdKey = BuildHoldKey(vehicleId, slotKey);
            try
            {
                if (!_multiplexer.IsConnected)
                {
                    return true;
                }

                var db = _multiplexer.GetDatabase();
                var acquired = await db.StringSetAsync(holdKey, userId.ToString(CultureInfo.InvariantCulture), ttl, When.NotExists);
                if (acquired)
                {
                    return true;
                }

                var existingOwner = await db.StringGetAsync(holdKey);
                if (!existingOwner.IsNullOrEmpty && int.TryParse(existingOwner.ToString(), out var ownerId) && ownerId == userId)
                {
                    await db.KeyExpireAsync(holdKey, ttl);
                    return true;
                }

                return false;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Redis AcquireBookingHoldAsync degraded gracefully for {HoldKey}.", holdKey);
                return true;
            }
        }

        public async Task<int?> GetBookingHoldOwnerAsync(int vehicleId, string slotKey)
        {
            var holdKey = BuildHoldKey(vehicleId, slotKey);
            try
            {
                if (!_multiplexer.IsConnected)
                {
                    return null;
                }

                var db = _multiplexer.GetDatabase();
                var val = await db.StringGetAsync(holdKey);
                if (!val.IsNullOrEmpty && int.TryParse(val.ToString(), out var ownerId))
                {
                    return ownerId;
                }

                return null;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Redis GetBookingHoldOwnerAsync fallback for {HoldKey}.", holdKey);
                return null;
            }
        }

        public async Task ReleaseBookingHoldAsync(int vehicleId, string slotKey)
        {
            var holdKey = BuildHoldKey(vehicleId, slotKey);
            await RemoveAsync(holdKey);
        }

        public async Task<long> IncrementRateCounterAsync(string key, TimeSpan window)
        {
            try
            {
                if (!_multiplexer.IsConnected)
                {
                    return 1;
                }

                var db = _multiplexer.GetDatabase();
                var count = await db.StringIncrementAsync(key);
                if (count == 1)
                {
                    await db.KeyExpireAsync(key, window);
                }

                return count;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Redis IncrementRateCounterAsync fallback for {Key}.", key);
                return 1;
            }
        }

        public async Task IncrementVehicleBookingScoreAsync(int vehicleId)
        {
            try
            {
                if (!_multiplexer.IsConnected)
                {
                    return;
                }

                var db = _multiplexer.GetDatabase();
                await db.SortedSetIncrementAsync(LeaderboardBookedVehiclesKey, vehicleId.ToString(CultureInfo.InvariantCulture), 1.0);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Redis IncrementVehicleBookingScoreAsync skipped for vehicle {VehicleId}.", vehicleId);
            }
        }

        public async Task<List<int>> GetTopBookedVehicleIdsAsync(int count = 5)
        {
            var topIds = new List<int>();
            try
            {
                if (!_multiplexer.IsConnected)
                {
                    return topIds;
                }

                var db = _multiplexer.GetDatabase();
                var entries = await db.SortedSetRangeByRankWithScoresAsync(LeaderboardBookedVehiclesKey, 0, count - 1, Order.Descending);
                foreach (var entry in entries)
                {
                    if (int.TryParse(entry.Element.ToString(), out var vehicleId))
                    {
                        topIds.Add(vehicleId);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Redis GetTopBookedVehicleIdsAsync fallback triggered.");
            }

            return topIds;
        }

        public async Task SetVehiclePositionAsync(Telemetry telemetry)
        {
            var hashKey = $"vehicle:pos:{telemetry.CVehicleId}";
            try
            {
                if (!_multiplexer.IsConnected)
                {
                    return;
                }

                var db = _multiplexer.GetDatabase();
                var hashEntries = new HashEntry[]
                {
                    new HashEntry("vehicleId", telemetry.CVehicleId),
                    new HashEntry("bookingId", telemetry.CBookingId?.ToString(CultureInfo.InvariantCulture) ?? string.Empty),
                    new HashEntry("latitude", telemetry.CLatitude.ToString(CultureInfo.InvariantCulture)),
                    new HashEntry("longitude", telemetry.CLongitude.ToString(CultureInfo.InvariantCulture)),
                    new HashEntry("speedKmh", telemetry.CSpeedKmh.ToString(CultureInfo.InvariantCulture)),
                    new HashEntry("headingDegrees", telemetry.CHeadingDegrees),
                    new HashEntry("fuelPercent", telemetry.CFuelPercent),
                    new HashEntry("odometerKm", telemetry.COdometerKm),
                    new HashEntry("statusFlag", telemetry.CStatusFlag ?? "Normal"),
                    new HashEntry("recordedAt", telemetry.CRecordedAt.ToString("O")),
                    new HashEntry("registrationNumber", telemetry.RegistrationNumber ?? string.Empty),
                    new HashEntry("vehicleBrand", telemetry.VehicleBrand ?? string.Empty),
                    new HashEntry("vehicleModelName", telemetry.VehicleModelName ?? string.Empty),
                    new HashEntry("vehicleStatus", telemetry.VehicleStatus ?? "Available"),
                    new HashEntry("categoryName", telemetry.CategoryName ?? string.Empty),
                    new HashEntry("currentCity", telemetry.CurrentCity ?? string.Empty)
                };

                await db.HashSetAsync(hashKey, hashEntries);
                await db.KeyExpireAsync(hashKey, TimeSpan.FromMinutes(30));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Redis SetVehiclePositionAsync skipped for {HashKey}.", hashKey);
            }
        }

        public async Task<List<Telemetry>> GetAllVehiclePositionsAsync(IEnumerable<int> vehicleIds)
        {
            var result = new List<Telemetry>();
            try
            {
                if (!_multiplexer.IsConnected)
                {
                    return result;
                }

                var db = _multiplexer.GetDatabase();
                foreach (var vid in vehicleIds)
                {
                    var hashKey = $"vehicle:pos:{vid}";
                    var entries = await db.HashGetAllAsync(hashKey);
                    if (entries == null || entries.Length == 0)
                    {
                        continue;
                    }

                    var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var entry in entries)
                    {
                        dict[entry.Name.ToString()] = entry.Value.ToString();
                    }

                    var item = new Telemetry
                    {
                        CVehicleId = vid,
                        CBookingId = dict.TryGetValue("bookingId", out var bStr) && int.TryParse(bStr, out var bId) ? bId : null,
                        CLatitude = dict.TryGetValue("latitude", out var latStr) && decimal.TryParse(latStr, NumberStyles.Any, CultureInfo.InvariantCulture, out var lat) ? lat : 0m,
                        CLongitude = dict.TryGetValue("longitude", out var lngStr) && decimal.TryParse(lngStr, NumberStyles.Any, CultureInfo.InvariantCulture, out var lng) ? lng : 0m,
                        CSpeedKmh = dict.TryGetValue("speedKmh", out var spdStr) && decimal.TryParse(spdStr, NumberStyles.Any, CultureInfo.InvariantCulture, out var spd) ? spd : 0m,
                        CHeadingDegrees = dict.TryGetValue("headingDegrees", out var hdgStr) && int.TryParse(hdgStr, out var hdg) ? hdg : 0,
                        CFuelPercent = dict.TryGetValue("fuelPercent", out var fuelStr) && int.TryParse(fuelStr, out var fuel) ? fuel : 100,
                        COdometerKm = dict.TryGetValue("odometerKm", out var odoStr) && int.TryParse(odoStr, out var odo) ? odo : 0,
                        CStatusFlag = dict.TryGetValue("statusFlag", out var flag) ? flag : "Normal",
                        CRecordedAt = dict.TryGetValue("recordedAt", out var recStr) && DateTime.TryParse(recStr, null, DateTimeStyles.RoundtripKind, out var recDt) ? recDt : DateTime.UtcNow,
                        RegistrationNumber = dict.TryGetValue("registrationNumber", out var reg) ? reg : null,
                        VehicleBrand = dict.TryGetValue("vehicleBrand", out var brand) ? brand : null,
                        VehicleModelName = dict.TryGetValue("vehicleModelName", out var model) ? model : null,
                        VehicleStatus = dict.TryGetValue("vehicleStatus", out var vStat) ? vStat : null,
                        CategoryName = dict.TryGetValue("categoryName", out var cat) ? cat : null,
                        CurrentCity = dict.TryGetValue("currentCity", out var city) ? city : null
                    };

                    result.Add(item);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Redis GetAllVehiclePositionsAsync fallback triggered.");
            }

            return result;
        }

        private static string BuildHoldKey(int vehicleId, string slotKey)
        {
            return $"hold:vehicle:{vehicleId}:{slotKey}";
        }

        #endregion
    }
}
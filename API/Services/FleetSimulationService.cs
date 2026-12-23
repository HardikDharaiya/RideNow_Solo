using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Repositories.Interfaces;
using Repositories.Models;

namespace API.Services
{
    public class FleetSimulationService : IFleetSimulationService
    {
        #region Variable Declaration

        private const decimal MinGujaratLat = 20.050000m;
        private const decimal MaxGujaratLat = 24.650000m;
        private const decimal MinGujaratLng = 68.150000m;
        private const decimal MaxGujaratLng = 74.450000m;

        private static readonly (decimal Lat, decimal Lng, string City)[][] GujaratRoutes = new[]
        {
            new[]
            {
                (21.114100m, 72.741800m, "Surat"),
                (21.269000m, 72.956000m, "Surat"),
                (21.626400m, 73.015200m, "Bharuch"),
                (21.705100m, 72.995900m, "Bharuch"),
                (22.054000m, 73.123000m, "Vadodara"),
                (22.310600m, 73.172600m, "Vadodara")
            },
            new[]
            {
                (22.310600m, 73.172600m, "Vadodara"),
                (22.564500m, 72.928900m, "Anand"),
                (22.691600m, 72.863400m, "Nadiad"),
                (23.012000m, 72.510800m, "Ahmedabad"),
                (23.073400m, 72.626600m, "Ahmedabad"),
                (23.159400m, 72.683600m, "Gandhinagar")
            },
            new[]
            {
                (23.012000m, 72.510800m, "Ahmedabad"),
                (22.638000m, 72.195000m, "Ahmedabad"),
                (22.565000m, 71.811000m, "Surendranagar"),
                (22.424000m, 71.196000m, "Rajkot"),
                (22.296900m, 70.788000m, "Rajkot")
            },
            new[]
            {
                (21.141800m, 72.770900m, "Surat"),
                (20.946700m, 72.952000m, "Navsari"),
                (20.599200m, 72.934200m, "Valsad"),
                (20.371700m, 72.928800m, "Vapi")
            }
        };

        private static readonly HashSet<int> DemoCruiserVehicleIds = new HashSet<int> { 1, 4, 9, 17, 27, 33 };

        private readonly ConcurrentDictionary<int, TelemetryState> _fleetStates = new ConcurrentDictionary<int, TelemetryState>();
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<FleetSimulationService> _logger;
        private bool _isInitialized;

        #endregion

        #region Common

        public FleetSimulationService(
            IServiceScopeFactory scopeFactory,
            ILogger<FleetSimulationService> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        #endregion

        #region Functions

        public async Task InitializeFleetStateAsync()
        {
            if (_isInitialized && !_fleetStates.IsEmpty)
            {
                return;
            }

            using var scope = _scopeFactory.CreateScope();
            var telemetryRepo = scope.ServiceProvider.GetRequiredService<ITelemetryRepository>();
            var latestList = await telemetryRepo.GetLatestFleetPositionsFromDbAsync();

            foreach (var item in latestList)
            {
                var routeIdx = item.CVehicleId % GujaratRoutes.Length;
                var isMoving = string.Equals(item.VehicleStatus, "Rented", StringComparison.OrdinalIgnoreCase)
                    || DemoCruiserVehicleIds.Contains(item.CVehicleId);

                var state = new TelemetryState
                {
                    VehicleId = item.CVehicleId,
                    BookingId = item.CBookingId,
                    RegistrationNumber = item.RegistrationNumber ?? string.Empty,
                    Brand = item.VehicleBrand ?? string.Empty,
                    ModelName = item.VehicleModelName ?? string.Empty,
                    CategoryName = item.CategoryName ?? string.Empty,
                    VehicleStatus = item.VehicleStatus ?? "Available",
                    CurrentCity = item.CurrentCity ?? "Surat",
                    Latitude = item.CLatitude,
                    Longitude = item.CLongitude,
                    SpeedKmh = isMoving ? 58.00m : 0.00m,
                    HeadingDegrees = item.CHeadingDegrees,
                    FuelPercent = item.CFuelPercent,
                    OdometerKm = item.COdometerKm,
                    StatusFlag = item.CStatusFlag ?? "Normal",
                    RouteIndex = routeIdx,
                    WaypointIndex = item.CVehicleId % (GujaratRoutes[routeIdx].Length - 1),
                    SegmentProgress = 0.0,
                    IsCruising = isMoving,
                    RecordedAtUtc = DateTime.UtcNow
                };

                _fleetStates[item.CVehicleId] = state;
            }

            _isInitialized = true;
            _logger.LogInformation("FleetSimulationService initialized {Count} Gujarat fleet vehicles.", _fleetStates.Count);
        }

        public async Task AdvanceSimulationTickAsync()
        {
            if (!_isInitialized || _fleetStates.IsEmpty)
            {
                await InitializeFleetStateAsync();
            }

            using var scope = _scopeFactory.CreateScope();
            var cacheRepo = scope.ServiceProvider.GetService<ICacheRepository>();
            var mqRepo = scope.ServiceProvider.GetService<IMessageQueueRepository>();

            foreach (var kvp in _fleetStates)
            {
                var state = kvp.Value;
                if (state.IsCruising && !string.Equals(state.VehicleStatus, "Maintenance", StringComparison.OrdinalIgnoreCase))
                {
                    AdvanceVehicleAlongRoute(state);
                }
                else
                {
                    state.SpeedKmh = 0.00m;
                    state.RecordedAtUtc = DateTime.UtcNow;
                }

                var telemetry = MapStateToTelemetry(state);
                if (cacheRepo != null)
                {
                    await cacheRepo.SetVehiclePositionAsync(telemetry);
                }

                if (mqRepo != null && !string.Equals(state.StatusFlag, "Normal", StringComparison.OrdinalIgnoreCase))
                {
                    await PublishFleetAlertSafeAsync(mqRepo, telemetry, $"Telemetry alert ({state.StatusFlag}) detected for {state.RegistrationNumber} near {state.CurrentCity}.");
                    state.StatusFlag = "Normal";
                }
            }
        }

        public async Task<int> FlushTelemetryBatchToDatabaseAsync()
        {
            if (_fleetStates.IsEmpty)
            {
                return 0;
            }

            var batch = _fleetStates.Values
                .Where(s => s.IsCruising || !string.Equals(s.StatusFlag, "Normal", StringComparison.OrdinalIgnoreCase))
                .Select(MapStateToTelemetry)
                .ToList();

            if (batch.Count == 0)
            {
                return 0;
            }

            using var scope = _scopeFactory.CreateScope();
            var telemetryRepo = scope.ServiceProvider.GetRequiredService<ITelemetryRepository>();
            return await telemetryRepo.InsertBatchAsync(batch);
        }

        public async Task<List<Telemetry>> GetLiveFleetPositionsAsync()
        {
            if (!_isInitialized || _fleetStates.IsEmpty)
            {
                await InitializeFleetStateAsync();
            }

            using var scope = _scopeFactory.CreateScope();
            var cacheRepo = scope.ServiceProvider.GetService<ICacheRepository>();
            var vehicleIds = _fleetStates.Keys.OrderBy(id => id).ToList();

            if (cacheRepo != null && vehicleIds.Count > 0)
            {
                var redisPositions = await cacheRepo.GetAllVehiclePositionsAsync(vehicleIds);
                if (redisPositions.Count > 0)
                {
                    return redisPositions.OrderBy(t => t.CVehicleId).ToList();
                }
            }

            return _fleetStates.Values
                .OrderBy(s => s.VehicleId)
                .Select(MapStateToTelemetry)
                .ToList();
        }

        public async Task<List<Telemetry>> GetVehicleTrailAsync(int vehicleId, int limit = 50)
        {
            using var scope = _scopeFactory.CreateScope();
            var telemetryRepo = scope.ServiceProvider.GetRequiredService<ITelemetryRepository>();
            return await telemetryRepo.GetVehicleTrailAsync(vehicleId, limit);
        }

        public async Task<Telemetry> TriggerDemoAlertAsync(int vehicleId, string alertType)
        {
            if (!_isInitialized || _fleetStates.IsEmpty)
            {
                await InitializeFleetStateAsync();
            }

            if (!_fleetStates.TryGetValue(vehicleId, out var state))
            {
                throw new NotFoundException(MessageConstants.VehicleNotFound);
            }

            var normalizedAlert = string.IsNullOrWhiteSpace(alertType) ? "Overspeed" : alertType.Trim();
            string alertMessage;

            if (string.Equals(normalizedAlert, "LowFuel", StringComparison.OrdinalIgnoreCase))
            {
                state.FuelPercent = 11;
                state.StatusFlag = "LowFuel";
                alertMessage = $"Low fuel warning (11%) on {state.RegistrationNumber} ({state.Brand} {state.ModelName}) near {state.CurrentCity}.";
            }
            else if (string.Equals(normalizedAlert, "GeofenceExit", StringComparison.OrdinalIgnoreCase))
            {
                state.Latitude = 19.860000m;
                state.Longitude = 72.760000m;
                state.CurrentCity = "Outside Gujarat Border";
                state.StatusFlag = "GeofenceExit";
                alertMessage = $"Geofence boundary exit detected for {state.RegistrationNumber} south of Vapi highway corridor.";
            }
            else
            {
                state.SpeedKmh = 128.50m;
                state.StatusFlag = "Overspeed";
                alertMessage = $"Overspeed alert (128.5 km/h) recorded for {state.RegistrationNumber} ({state.Brand} {state.ModelName}) near {state.CurrentCity}.";
            }

            state.RecordedAtUtc = DateTime.UtcNow;
            var snapshot = MapStateToTelemetry(state);

            using var scope = _scopeFactory.CreateScope();
            var cacheRepo = scope.ServiceProvider.GetService<ICacheRepository>();
            var telemetryRepo = scope.ServiceProvider.GetRequiredService<ITelemetryRepository>();
            var mqRepo = scope.ServiceProvider.GetService<IMessageQueueRepository>();

            if (cacheRepo != null)
            {
                await cacheRepo.SetVehiclePositionAsync(snapshot);
            }

            await telemetryRepo.InsertBatchAsync(new List<Telemetry> { snapshot });

            if (mqRepo != null)
            {
                await PublishFleetAlertSafeAsync(mqRepo, snapshot, alertMessage);
            }

            return snapshot;
        }

        private static void AdvanceVehicleAlongRoute(TelemetryState state)
        {
            var route = GujaratRoutes[state.RouteIndex % GujaratRoutes.Length];
            var fromIdx = state.WaypointIndex % route.Length;
            var toIdx = (fromIdx + 1) % route.Length;

            var startPt = route[fromIdx];
            var endPt = route[toIdx];

            state.SegmentProgress += 0.14;
            if (state.SegmentProgress >= 1.0)
            {
                state.SegmentProgress = 0.0;
                state.WaypointIndex = toIdx;
                startPt = route[toIdx];
                endPt = route[(toIdx + 1) % route.Length];
            }

            var t = (decimal)state.SegmentProgress;
            var newLat = Math.Round(startPt.Lat + ((endPt.Lat - startPt.Lat) * t), 6);
            var newLng = Math.Round(startPt.Lng + ((endPt.Lng - startPt.Lng) * t), 6);

            var dLat = (double)(endPt.Lat - startPt.Lat);
            var dLng = (double)(endPt.Lng - startPt.Lng);
            var angleRad = Math.Atan2(dLng, dLat);
            var headingDeg = (int)Math.Round((angleRad * 180.0 / Math.PI) + 360.0) % 360;

            state.Latitude = newLat;
            state.Longitude = newLng;
            state.HeadingDegrees = headingDeg;
            state.CurrentCity = t < 0.5m ? startPt.City : endPt.City;
            state.SpeedKmh = Math.Round(56.0m + ((state.VehicleId * 7 + DateTime.UtcNow.Second) % 28), 2);
            state.OdometerKm += 1;

            if (DateTime.UtcNow.Second % 30 == 0 && state.FuelPercent > 20)
            {
                state.FuelPercent -= 1;
            }

            if (state.SpeedKmh > 110.00m)
            {
                state.StatusFlag = "Overspeed";
            }
            else if (state.FuelPercent < 15)
            {
                state.StatusFlag = "LowFuel";
            }
            else if (state.Latitude < MinGujaratLat || state.Latitude > MaxGujaratLat || state.Longitude < MinGujaratLng || state.Longitude > MaxGujaratLng)
            {
                state.StatusFlag = "GeofenceExit";
            }

            state.RecordedAtUtc = DateTime.UtcNow;
        }

        private static Telemetry MapStateToTelemetry(TelemetryState state)
        {
            return new Telemetry
            {
                CVehicleId = state.VehicleId,
                CBookingId = state.BookingId,
                CLatitude = state.Latitude,
                CLongitude = state.Longitude,
                CSpeedKmh = state.SpeedKmh,
                CHeadingDegrees = state.HeadingDegrees,
                CFuelPercent = state.FuelPercent,
                COdometerKm = state.OdometerKm,
                CStatusFlag = state.StatusFlag,
                CRecordedAt = state.RecordedAtUtc,
                RegistrationNumber = state.RegistrationNumber,
                VehicleBrand = state.Brand,
                VehicleModelName = state.ModelName,
                VehicleStatus = state.VehicleStatus,
                CategoryName = state.CategoryName,
                CurrentCity = state.CurrentCity
            };
        }

        private async Task PublishFleetAlertSafeAsync(IMessageQueueRepository mqRepo, Telemetry telemetry, string alertMessage)
        {
            try
            {
                await mqRepo.PublishEventAsync("fleet.alert", new
                {
                    vehicleId = telemetry.CVehicleId,
                    registrationNumber = telemetry.RegistrationNumber,
                    statusFlag = telemetry.CStatusFlag,
                    speedKmh = telemetry.CSpeedKmh,
                    fuelPercent = telemetry.CFuelPercent,
                    latitude = telemetry.CLatitude,
                    longitude = telemetry.CLongitude,
                    currentCity = telemetry.CurrentCity,
                    alertMessage = alertMessage,
                    occurredAtUtc = telemetry.CRecordedAt
                });
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "PublishFleetAlertSafeAsync skipped for vehicle {VehicleId}.", telemetry.CVehicleId);
            }
        }

        #endregion
    }
}
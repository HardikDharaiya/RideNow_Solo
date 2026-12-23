using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Repositories.Models;

namespace API.Services
{
    public interface IFleetSimulationService
    {
        #region Functions

        Task InitializeFleetStateAsync();

        Task AdvanceSimulationTickAsync();

        Task<int> FlushTelemetryBatchToDatabaseAsync();

        Task<List<Telemetry>> GetLiveFleetPositionsAsync();

        Task<List<Telemetry>> GetVehicleTrailAsync(int vehicleId, int limit = 50);

        Task<Telemetry> TriggerDemoAlertAsync(int vehicleId, string alertType);

        #endregion
    }
}
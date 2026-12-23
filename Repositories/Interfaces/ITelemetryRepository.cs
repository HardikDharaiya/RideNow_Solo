using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Repositories.Models;

namespace Repositories.Interfaces
{
    public interface ITelemetryRepository
    {
        #region Functions

        Task<int> InsertBatchAsync(List<Telemetry> telemetryBatch);

        Task<List<Telemetry>> GetLatestFleetPositionsFromDbAsync();

        Task<List<Telemetry>> GetVehicleTrailAsync(int vehicleId, int limit = 50);

        #endregion
    }
}
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Repositories.Models;

namespace Repositories.Interfaces
{
    public interface ILookupRepository
    {
        #region Functions

        Task<bool> CheckDatabaseHealthAsync();

        Task<List<string>> GetActiveCitiesAsync();

        Task<List<Vehicle>> GetVehiclesByIdsAsync(List<int> vehicleIds);

        #endregion
    }
}
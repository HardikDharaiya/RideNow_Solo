using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Repositories.Models;

namespace Repositories.Interfaces
{
    public interface ILocationRepository
    {
        #region Functions

        Task<List<Location>> GetAllActiveAsync();

        Task<List<Location>> GetByCityAsync(string city);

        Task<Location?> GetByIdAsync(int locationId);

        Task<int> CreateAsync(Location location);

        Task<bool> UpdateAsync(Location location);

        Task<bool> DeleteAsync(int locationId);

        #endregion
    }
}
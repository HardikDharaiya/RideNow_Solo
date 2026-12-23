using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Repositories.Models;

namespace Repositories.Interfaces
{
    public interface ISearchRepository
    {
        #region Functions

        Task EnsureIndexCreatedAsync();

        Task BulkIndexVehiclesAsync(IEnumerable<Vehicle> vehicles);

        Task IndexVehicleAsync(Vehicle vehicle);

        Task DeleteVehicleFromIndexAsync(int vehicleId);

        Task<Dictionary<string, object?>> SearchVehiclesAsync(string? queryText, int? categoryId, string? city, string? transmission, string? fuelType, int? minSeats, decimal? minPrice, decimal? maxPrice, List<int>? excludedVehicleIds, string? sortBy, int page, int pageSize);

        Task<List<string>> SuggestVehiclesAsync(string prefixText, int limit = 8);

        #endregion
    }
}
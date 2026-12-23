using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Repositories.Models;

namespace Repositories.Interfaces
{
    public interface IVehicleRepository
    {
        #region Functions

        Task<PagedResult<Vehicle>> GetPagedAsync(int page, int pageSize, string? search, int? categoryId, int? locationId, string? status, string? sortField, string? sortDir);

        Task<List<Vehicle>> GetAllForSearchIndexAsync();

        Task<Vehicle?> GetByIdAsync(int vehicleId);

        Task<bool> ExistsByPlateAsync(string registrationNumber, int? excludeVehicleId = null);

        Task<int> CreateAsync(Vehicle vehicle);

        Task<bool> UpdateAsync(Vehicle vehicle);

        Task<bool> UpdateStatusAsync(int vehicleId, string status);

        Task<bool> UpdateMileageAndFuelAsync(int vehicleId, int mileageKm, int fuelPercent);

        Task<bool> SoftDeleteAsync(int vehicleId);

        Task<int> AddGalleryImageAsync(VehicleImage image);

        Task<List<VehicleImage>> GetGalleryImagesAsync(int vehicleId);

        #endregion
    }
}
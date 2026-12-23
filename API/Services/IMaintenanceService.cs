using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Repositories.Models;

namespace API.Services
{
    public interface IMaintenanceService
    {
        #region Functions

        Task<List<MaintenancePlan>> GetAllPlansAsync();

        Task<int> CreatePlanAsync(MaintenancePlan plan);

        Task<bool> UpdatePlanAsync(MaintenancePlan plan);

        Task<List<Dictionary<string, object?>>> GetMaintenanceDueListAsync();

        Task<PagedResult<MaintenanceJob>> GetJobsPagedAsync(int page, int pageSize, string? statusFilter, int? vehicleId);

        Task<int> ScheduleJobAsync(MaintenanceJob job);

        Task<bool> CompleteJobAsync(int maintenanceJobId, MaintenanceCompleteRequest request);

        Task<int> ScanAndNotifyDueVehiclesAsync();

        #endregion
    }
}
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Repositories.Interfaces;
using Repositories.Models;

namespace API.Services
{
    public class MaintenanceService : IMaintenanceService
    {
        #region Variable Declaration

        private readonly IMaintenanceRepository _maintenanceRepository;
        private readonly IVehicleRepository _vehicleRepository;
        private readonly ISearchRepository? _searchRepository;
        private readonly IMessageQueueRepository? _messageQueueRepository;

        #endregion

        #region Common

        public MaintenanceService(
            IMaintenanceRepository maintenanceRepository,
            IVehicleRepository vehicleRepository,
            ISearchRepository? searchRepository = null,
            IMessageQueueRepository? messageQueueRepository = null)
        {
            _maintenanceRepository = maintenanceRepository;
            _vehicleRepository = vehicleRepository;
            _searchRepository = searchRepository;
            _messageQueueRepository = messageQueueRepository;
        }

        #endregion

        #region Functions

        public async Task<List<MaintenancePlan>> GetAllPlansAsync()
        {
            return await _maintenanceRepository.GetAllPlansAsync();
        }

        public async Task<int> CreatePlanAsync(MaintenancePlan plan)
        {
            return await _maintenanceRepository.CreatePlanAsync(plan);
        }

        public async Task<bool> UpdatePlanAsync(MaintenancePlan plan)
        {
            return await _maintenanceRepository.UpdatePlanAsync(plan);
        }

        public async Task<List<Dictionary<string, object?>>> GetMaintenanceDueListAsync()
        {
            return await _maintenanceRepository.GetMaintenanceDueListAsync();
        }

        public async Task<PagedResult<MaintenanceJob>> GetJobsPagedAsync(
            int page,
            int pageSize,
            string? statusFilter,
            int? vehicleId)
        {
            return await _maintenanceRepository.GetJobsPagedAsync(page, pageSize, statusFilter, vehicleId);
        }

        public async Task<int> ScheduleJobAsync(MaintenanceJob job)
        {
            var vehicle = await _vehicleRepository.GetByIdAsync(job.CVehicleId);
            if (vehicle == null)
            {
                throw new NotFoundException(MessageConstants.VehicleNotFound);
            }

            var jobId = await _maintenanceRepository.ScheduleJobAsync(job);

            var updatedVehicle = await _vehicleRepository.GetByIdAsync(job.CVehicleId);
            await SyncVehicleToSearchIndexSafeAsync(updatedVehicle);

            await PublishMaintenanceEventSafeAsync(new
            {
                maintenanceJobId = jobId,
                vehicleId = vehicle.CVehicleId,
                registrationNumber = vehicle.CRegistrationNumber,
                brand = vehicle.CBrand,
                modelName = vehicle.CModelName,
                jobType = job.CJobType,
                scheduledDate = job.CScheduledDate,
                workshopName = job.CWorkshopName
            });

            return jobId;
        }

        public async Task<bool> CompleteJobAsync(int maintenanceJobId, MaintenanceCompleteRequest request)
        {
            var completed = await _maintenanceRepository.CompleteJobAsync(
                maintenanceJobId,
                request.ActualCost,
                request.OdometerAtService);

            if (completed && _searchRepository != null)
            {
                try
                {
                    var allActive = await _vehicleRepository.GetAllForSearchIndexAsync();
                    await _searchRepository.BulkIndexVehiclesAsync(allActive);
                }
                catch
                {
                }
            }

            return completed;
        }

        public async Task<int> ScanAndNotifyDueVehiclesAsync()
        {
            var dueList = await _maintenanceRepository.GetMaintenanceDueListAsync();
            var alertCount = 0;

            foreach (var row in dueList)
            {
                var dueReason = row.TryGetValue("cDueReason", out var rObj) ? rObj?.ToString() : string.Empty;
                if (string.Equals(dueReason, "MileageThresholdExceeded", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(dueReason, "TimeIntervalExceeded", StringComparison.OrdinalIgnoreCase))
                {
                    alertCount++;
                    await PublishMaintenanceEventSafeAsync(row);
                }
            }

            return alertCount;
        }

        private async Task SyncVehicleToSearchIndexSafeAsync(Vehicle? vehicle)
        {
            if (_searchRepository == null || vehicle == null)
            {
                return;
            }

            try
            {
                await _searchRepository.IndexVehicleAsync(vehicle);
            }
            catch
            {
            }
        }

        private async Task PublishMaintenanceEventSafeAsync(object payload)
        {
            if (_messageQueueRepository == null)
            {
                return;
            }

            try
            {
                await _messageQueueRepository.PublishEventAsync("maintenance.due", payload);
            }
            catch
            {
            }
        }

        #endregion
    }
}
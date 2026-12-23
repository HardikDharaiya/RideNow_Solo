using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using API.Filters;
using API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Repositories.Models;

namespace API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "Admin")]
    [ServiceFilter(typeof(AuditLogFilter))]
    public class MaintenanceController : ControllerBase
    {
        #region Variable Declaration

        private readonly IMaintenanceService _maintenanceService;

        #endregion

        #region Common

        public MaintenanceController(IMaintenanceService maintenanceService)
        {
            _maintenanceService = maintenanceService;
        }

        #endregion

        #region Events

        [HttpGet("plans")]
        public async Task<IActionResult> GetPlans()
        {
            var plans = await _maintenanceService.GetAllPlansAsync();
            return Ok(ApiResponse<List<MaintenancePlan>>.Ok(plans, MessageConstants.MaintenanceListLoaded));
        }

        [HttpPost("plans")]
        public async Task<IActionResult> CreatePlan([FromBody] MaintenancePlan plan)
        {
            var planId = await _maintenanceService.CreatePlanAsync(plan);
            plan.CMaintenancePlanId = planId;
            return StatusCode(StatusCodes.Status201Created, ApiResponse<MaintenancePlan>.Ok(plan, MessageConstants.MaintenanceScheduledSuccess));
        }

        [HttpPut("plans/{id:int}")]
        public async Task<IActionResult> UpdatePlan(int id, [FromBody] MaintenancePlan plan)
        {
            plan.CMaintenancePlanId = id;
            var updated = await _maintenanceService.UpdatePlanAsync(plan);
            if (!updated)
            {
                throw new NotFoundException(MessageConstants.ValidationSummaryError);
            }

            return Ok(ApiResponse<MaintenancePlan>.Ok(plan, MessageConstants.MaintenanceScheduledSuccess));
        }

        [HttpGet("due")]
        public async Task<IActionResult> GetDueVehicles()
        {
            var dueList = await _maintenanceService.GetMaintenanceDueListAsync();
            return Ok(ApiResponse<List<Dictionary<string, object?>>>.Ok(dueList, MessageConstants.MaintenanceListLoaded));
        }

        [HttpGet("jobs")]
        public async Task<IActionResult> GetJobsPaged(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 10,
            [FromQuery] string? status = null,
            [FromQuery] int? vehicleId = null)
        {
            var paged = await _maintenanceService.GetJobsPagedAsync(page, pageSize, status, vehicleId);
            return Ok(ApiResponse<PagedResult<MaintenanceJob>>.Ok(paged, MessageConstants.MaintenanceListLoaded));
        }

        [HttpPost("jobs")]
        public async Task<IActionResult> ScheduleJob([FromBody] MaintenanceJob job)
        {
            var jobId = await _maintenanceService.ScheduleJobAsync(job);
            job.CMaintenanceJobId = jobId;
            return StatusCode(StatusCodes.Status201Created, ApiResponse<MaintenanceJob>.Ok(job, MessageConstants.MaintenanceScheduledSuccess));
        }

        [HttpPut("jobs/{id:int}/complete")]
        public async Task<IActionResult> CompleteJob(int id, [FromBody] MaintenanceCompleteRequest request)
        {
            var completed = await _maintenanceService.CompleteJobAsync(id, request);
            if (!completed)
            {
                throw new NotFoundException(MessageConstants.ValidationSummaryError);
            }

            return Ok(ApiResponse<object>.Ok(new { maintenanceJobId = id, status = "Completed" }, MessageConstants.MaintenanceCompletedSuccess));
        }

        #endregion
    }
}
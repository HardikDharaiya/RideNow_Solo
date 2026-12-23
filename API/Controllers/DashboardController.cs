using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Repositories.Interfaces;
using Repositories.Models;

namespace API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "Admin")]
    public class DashboardController : ControllerBase
    {
        #region Variable Declaration

        private readonly IReportRepository _reportRepository;
        private readonly ILookupRepository _lookupRepository;
        private readonly IAuditRepository _auditRepository;
        private readonly ICacheRepository? _cacheRepository;

        #endregion

        #region Common

        public DashboardController(
            IReportRepository reportRepository,
            ILookupRepository lookupRepository,
            IAuditRepository auditRepository,
            ICacheRepository? cacheRepository = null)
        {
            _reportRepository = reportRepository;
            _lookupRepository = lookupRepository;
            _auditRepository = auditRepository;
            _cacheRepository = cacheRepository;
        }

        #endregion

        #region Events

        [HttpGet("summary")]
        public async Task<IActionResult> GetExecutiveSummary()
        {
            var kpiTask = _reportRepository.GetKpiCountsAsync();
            var trendTask = _reportRepository.GetMonthlyRevenueTrendAsync(12);
            var categoryTask = _reportRepository.GetCategoryUtilizationBreakdownAsync();
            var auditTask = _auditRepository.GetPagedAsync(1, 8, null, null);
            var topIdsTask = _cacheRepository != null
                ? _cacheRepository.GetTopBookedVehicleIdsAsync(5)
                : Task.FromResult(new List<int>());

            await Task.WhenAll(kpiTask, trendTask, categoryTask, auditTask, topIdsTask);

            var topIds = topIdsTask.Result;
            if (topIds.Count == 0)
            {
                topIds = new List<int> { 17, 1, 9, 27, 33 };
            }

            var topVehicles = await _lookupRepository.GetVehiclesByIdsAsync(topIds);

            var payload = new Dictionary<string, object?>
            {
                ["kpis"] = kpiTask.Result,
                ["monthlyTrend"] = trendTask.Result,
                ["categoryBreakdown"] = categoryTask.Result,
                ["topBookedVehicles"] = topVehicles,
                ["recentAuditLogs"] = auditTask.Result.Data
            };

            return Ok(ApiResponse<Dictionary<string, object?>>.Ok(payload, MessageConstants.DashboardSummaryLoaded));
        }

        [HttpGet("audit-logs")]
        public async Task<IActionResult> GetAuditLogsPaged(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 15,
            [FromQuery] string? entityName = null,
            [FromQuery] string? actionFilter = null)
        {
            var paged = await _auditRepository.GetPagedAsync(page, pageSize, entityName, actionFilter);
            return Ok(ApiResponse<PagedResult<AuditLog>>.Ok(paged, MessageConstants.AuditLogListLoaded));
        }

        #endregion
    }
}
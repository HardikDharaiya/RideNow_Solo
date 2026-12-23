using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using API.Filters;
using API.Services;
using Repositories.Models;

namespace API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "Admin")]
    public class FleetController : ControllerBase
    {
        #region Variable Declaration

        private readonly IFleetSimulationService _fleetSimulationService;

        #endregion

        #region Common

        public FleetController(IFleetSimulationService fleetSimulationService)
        {
            _fleetSimulationService = fleetSimulationService;
        }

        #endregion

        #region Events

        [HttpGet("live")]
        public async Task<IActionResult> GetLivePositions()
        {
            var positions = await _fleetSimulationService.GetLiveFleetPositionsAsync();
            return Ok(ApiResponse<List<Telemetry>>.Ok(positions, MessageConstants.FleetTelemetryLoaded));
        }

        [HttpGet("{vehicleId:int}/trail")]
        public async Task<IActionResult> GetVehicleTrail(int vehicleId, [FromQuery] int limit = 50)
        {
            var trail = await _fleetSimulationService.GetVehicleTrailAsync(vehicleId, limit);
            return Ok(ApiResponse<List<Telemetry>>.Ok(trail, MessageConstants.FleetTelemetryLoaded));
        }

        [HttpPost("{vehicleId:int}/simulate-alert")]
        [ServiceFilter(typeof(AuditLogFilter))]
        public async Task<IActionResult> SimulateTelemetryAlert(int vehicleId, [FromBody] FleetAlertRequest request)
        {
            var alertSnapshot = await _fleetSimulationService.TriggerDemoAlertAsync(vehicleId, request.AlertType);
            return Ok(ApiResponse<Telemetry>.Ok(alertSnapshot, MessageConstants.FleetAlertSimulated));
        }

        #endregion
    }
}
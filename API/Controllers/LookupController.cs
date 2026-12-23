using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Repositories.Interfaces;
using Repositories.Models;

namespace API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class LookupController : ControllerBase
    {
        #region Variable Declaration

        private const string CacheKeyCities = "cache:cities:active";

        private readonly ILookupRepository _lookupRepository;
        private readonly ICacheRepository? _cacheRepository;

        #endregion

        #region Common

        public LookupController(
            ILookupRepository lookupRepository,
            ICacheRepository? cacheRepository = null)
        {
            _lookupRepository = lookupRepository;
            _cacheRepository = cacheRepository;
        }

        #endregion

        #region Events

        [HttpGet("health")]
        [AllowAnonymous]
        public async Task<IActionResult> GetHealth()
        {
            var isDbHealthy = await _lookupRepository.CheckDatabaseHealthAsync();
            var payload = new Dictionary<string, object>
            {
                ["service"] = "RideNow.API",
                ["databaseHealthy"] = isDbHealthy,
                ["timestampUtc"] = DateTime.UtcNow
            };

            return Ok(ApiResponse<object>.Ok(payload, MessageConstants.HealthCheckSuccess));
        }

        [HttpGet("cities")]
        [AllowAnonymous]
        public async Task<IActionResult> GetActiveCities()
        {
            if (_cacheRepository != null)
            {
                var cached = await _cacheRepository.GetAsync<List<string>>(CacheKeyCities);
                if (cached != null && cached.Count > 0)
                {
                    return Ok(ApiResponse<List<string>>.Ok(cached, MessageConstants.LocationListLoaded));
                }
            }

            var cities = await _lookupRepository.GetActiveCitiesAsync();

            if (_cacheRepository != null)
            {
                await _cacheRepository.SetAsync(CacheKeyCities, cities, TimeSpan.FromMinutes(5));
            }

            return Ok(ApiResponse<List<string>>.Ok(cities, MessageConstants.LocationListLoaded));
        }

        [HttpGet("popular-vehicles")]
        [AllowAnonymous]
        public async Task<IActionResult> GetPopularVehicles([FromQuery] int count = 5)
        {
            var safeCount = count < 1 ? 5 : (count > 12 ? 12 : count);
            var topIds = new List<int>();

            if (_cacheRepository != null)
            {
                topIds = await _cacheRepository.GetTopBookedVehicleIdsAsync(safeCount);
            }

            if (topIds.Count == 0)
            {
                topIds = Enumerable.Range(1, safeCount).ToList();
            }

            var vehicles = await _lookupRepository.GetVehiclesByIdsAsync(topIds);
            return Ok(ApiResponse<List<Vehicle>>.Ok(vehicles, MessageConstants.VehicleListLoaded));
        }

        #endregion
    }
}
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using API.Filters;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Repositories.Interfaces;
using Repositories.Models;

namespace API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [ServiceFilter(typeof(AuditLogFilter))]
    public class LocationController : ControllerBase
    {
        #region Variable Declaration

        private const string CacheKeyAllLocations = "cache:locations:all";

        private readonly ILocationRepository _locationRepository;
        private readonly ICacheRepository? _cacheRepository;

        #endregion

        #region Common

        public LocationController(
            ILocationRepository locationRepository,
            ICacheRepository? cacheRepository = null)
        {
            _locationRepository = locationRepository;
            _cacheRepository = cacheRepository;
        }

        #endregion

        #region Events

        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> GetAll([FromQuery] string? city = null)
        {
            if (!string.IsNullOrWhiteSpace(city))
            {
                var filtered = await _locationRepository.GetByCityAsync(city);
                return Ok(ApiResponse<List<Location>>.Ok(filtered, MessageConstants.LocationListLoaded));
            }

            if (_cacheRepository != null)
            {
                var cached = await _cacheRepository.GetAsync<List<Location>>(CacheKeyAllLocations);
                if (cached != null && cached.Count > 0)
                {
                    return Ok(ApiResponse<List<Location>>.Ok(cached, MessageConstants.LocationListLoaded));
                }
            }

            var locations = await _locationRepository.GetAllActiveAsync();

            if (_cacheRepository != null)
            {
                await _cacheRepository.SetAsync(CacheKeyAllLocations, locations, TimeSpan.FromMinutes(5));
            }

            return Ok(ApiResponse<List<Location>>.Ok(locations, MessageConstants.LocationListLoaded));
        }

        [HttpGet("{id:int}")]
        [AllowAnonymous]
        public async Task<IActionResult> GetById(int id)
        {
            var location = await _locationRepository.GetByIdAsync(id);
            if (location == null)
            {
                throw new NotFoundException(MessageConstants.LocationNotFound);
            }

            return Ok(ApiResponse<Location>.Ok(location, MessageConstants.LocationListLoaded));
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Create([FromBody] Location location)
        {
            var newId = await _locationRepository.CreateAsync(location);
            location.CLocationId = newId;

            if (_cacheRepository != null)
            {
                await _cacheRepository.RemoveAsync(CacheKeyAllLocations);
            }

            return StatusCode(StatusCodes.Status201Created, ApiResponse<Location>.Ok(location, MessageConstants.LocationSavedSuccess));
        }

        [HttpPut("{id:int}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Update(int id, [FromBody] Location location)
        {
            location.CLocationId = id;
            var updated = await _locationRepository.UpdateAsync(location);
            if (!updated)
            {
                throw new NotFoundException(MessageConstants.LocationNotFound);
            }

            if (_cacheRepository != null)
            {
                await _cacheRepository.RemoveAsync(CacheKeyAllLocations);
            }

            return Ok(ApiResponse<Location>.Ok(location, MessageConstants.LocationUpdatedSuccess));
        }

        [HttpDelete("{id:int}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Delete(int id)
        {
            var deleted = await _locationRepository.DeleteAsync(id);
            if (!deleted)
            {
                throw new NotFoundException(MessageConstants.LocationNotFound);
            }

            if (_cacheRepository != null)
            {
                await _cacheRepository.RemoveAsync(CacheKeyAllLocations);
            }

            return Ok(ApiResponse<object>.Ok(null, MessageConstants.LocationDeletedSuccess));
        }

        #endregion
    }
}
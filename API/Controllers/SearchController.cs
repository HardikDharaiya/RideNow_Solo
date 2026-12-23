using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Repositories.Interfaces;
using Repositories.Models;

namespace API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [EnableRateLimiting("SearchPolicy")]
    public class SearchController : ControllerBase
    {
        #region Variable Declaration

        private readonly ISearchRepository _searchRepository;
        private readonly IVehicleRepository _vehicleRepository;
        private readonly IBookingRepository _bookingRepository;
        private readonly IPolicyRepository _policyRepository;

        #endregion

        #region Common

        public SearchController(
            ISearchRepository searchRepository,
            IVehicleRepository vehicleRepository,
            IBookingRepository bookingRepository,
            IPolicyRepository policyRepository)
        {
            _searchRepository = searchRepository;
            _vehicleRepository = vehicleRepository;
            _bookingRepository = bookingRepository;
            _policyRepository = policyRepository;
        }

        #endregion

        #region Events

        [HttpGet("vehicles")]
        [AllowAnonymous]
        public async Task<IActionResult> SearchVehicles(
            [FromQuery] string? q = null,
            [FromQuery] int? categoryId = null,
            [FromQuery] string? city = null,
            [FromQuery] int? locationId = null,
            [FromQuery] string? transmission = null,
            [FromQuery] string? fuelType = null,
            [FromQuery] int? minSeats = null,
            [FromQuery] decimal? minPrice = null,
            [FromQuery] decimal? maxPrice = null,
            [FromQuery] DateTime? pickupUtc = null,
            [FromQuery] DateTime? returnUtc = null,
            [FromQuery] string? sortBy = null,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 9)
        {
            var excludedIds = new List<int>();
            if (pickupUtc.HasValue && returnUtc.HasValue && returnUtc.Value > pickupUtc.Value)
            {
                var bufferRaw = await _policyRepository.GetValueByKeyAsync("BUFFER_MINUTES");
                var bufferMinutes = int.TryParse(bufferRaw, out var parsedBuffer) && parsedBuffer >= 0 ? parsedBuffer : 60;
                excludedIds = await _bookingRepository.GetUnavailableVehicleIdsAsync(pickupUtc.Value, returnUtc.Value, bufferMinutes);
            }

            try
            {
                var esResult = await _searchRepository.SearchVehiclesAsync(
                    q,
                    categoryId,
                    city,
                    transmission,
                    fuelType,
                    minSeats,
                    minPrice,
                    maxPrice,
                    excludedIds,
                    sortBy,
                    page,
                    pageSize);

                if (locationId.HasValue && locationId.Value > 0 && esResult.TryGetValue("data", out var dataObj) && dataObj is List<Vehicle> list)
                {
                    var filteredByHub = list.Where(v => v.CLocationId == locationId.Value).ToList();
                    esResult["data"] = filteredByHub;
                    esResult["total"] = filteredByHub.Count;
                }

                return Ok(ApiResponse<Dictionary<string, object?>>.Ok(esResult, MessageConstants.SearchResultsLoaded));
            }
            catch
            {
                var fallback = await BuildPostgresFallbackSearchAsync(
                    q,
                    categoryId,
                    city,
                    locationId,
                    transmission,
                    fuelType,
                    minSeats,
                    minPrice,
                    maxPrice,
                    excludedIds,
                    page,
                    pageSize);

                return Ok(ApiResponse<Dictionary<string, object?>>.Ok(fallback, MessageConstants.SearchResultsLoaded));
            }
        }

        [HttpGet("suggest")]
        [AllowAnonymous]
        public async Task<IActionResult> Suggest([FromQuery] string? prefix = null, [FromQuery] int limit = 8)
        {
            if (string.IsNullOrWhiteSpace(prefix))
            {
                return Ok(ApiResponse<List<string>>.Ok(new List<string>(), MessageConstants.SearchResultsLoaded));
            }

            var safeLimit = limit < 1 ? 5 : (limit > 15 ? 15 : limit);
            var suggestions = await _searchRepository.SuggestVehiclesAsync(prefix, safeLimit);
            return Ok(ApiResponse<List<string>>.Ok(suggestions, MessageConstants.SearchResultsLoaded));
        }

        [HttpPost("reindex")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> ReindexAll()
        {
            await _searchRepository.EnsureIndexCreatedAsync();
            var vehicles = await _vehicleRepository.GetAllForSearchIndexAsync();
            await _searchRepository.BulkIndexVehiclesAsync(vehicles);
            return Ok(ApiResponse<object>.Ok(new { indexedCount = vehicles.Count }, MessageConstants.VehicleListLoaded));
        }

        #endregion

        #region Functions

        private async Task<Dictionary<string, object?>> BuildPostgresFallbackSearchAsync(
            string? q,
            int? categoryId,
            string? city,
            int? locationId,
            string? transmission,
            string? fuelType,
            int? minSeats,
            decimal? minPrice,
            decimal? maxPrice,
            List<int> excludedIds,
            int page,
            int pageSize)
        {
            var allVehicles = await _vehicleRepository.GetAllForSearchIndexAsync();
            var query = allVehicles.Where(v => string.Equals(v.CStatus, "Available", StringComparison.OrdinalIgnoreCase));

            if (excludedIds.Count > 0)
            {
                query = query.Where(v => !excludedIds.Contains(v.CVehicleId));
            }
            if (categoryId.HasValue && categoryId.Value > 0)
            {
                query = query.Where(v => v.CCategoryId == categoryId.Value);
            }
            if (!string.IsNullOrWhiteSpace(city))
            {
                query = query.Where(v => string.Equals(v.City, city.Trim(), StringComparison.OrdinalIgnoreCase));
            }
            if (locationId.HasValue && locationId.Value > 0)
            {
                query = query.Where(v => v.CLocationId == locationId.Value);
            }
            if (minPrice.HasValue)
            {
                query = query.Where(v => v.DailyRate >= minPrice.Value);
            }
            if (maxPrice.HasValue)
            {
                query = query.Where(v => v.DailyRate <= maxPrice.Value);
            }
            if (!string.IsNullOrWhiteSpace(q))
            {
                var term = q.Trim();
                query = query.Where(v =>
                    (v.CBrand != null && v.CBrand.Contains(term, StringComparison.OrdinalIgnoreCase))
                    || (v.CModelName != null && v.CModelName.Contains(term, StringComparison.OrdinalIgnoreCase))
                    || (v.City != null && v.City.Contains(term, StringComparison.OrdinalIgnoreCase))
                    || (v.CategoryName != null && v.CategoryName.Contains(term, StringComparison.OrdinalIgnoreCase)));
            }

            var filteredList = query.ToList();
            if (!string.IsNullOrWhiteSpace(transmission) || !string.IsNullOrWhiteSpace(fuelType) || (minSeats.HasValue && minSeats.Value > 0))
            {
                filteredList = filteredList.Where(v => MatchesSpecFilter(v.CSpecs, transmission, fuelType, minSeats)).ToList();
            }

            var safePage = page < 1 ? 1 : page;
            var safeSize = pageSize < 1 ? 9 : pageSize;
            var pagedItems = filteredList.Skip((safePage - 1) * safeSize).Take(safeSize).ToList();

            return new Dictionary<string, object?>
            {
                ["data"] = pagedItems,
                ["total"] = filteredList.Count,
                ["page"] = safePage,
                ["pageSize"] = safeSize,
                ["facets"] = new Dictionary<string, Dictionary<string, int>>(),
                ["searchEngine"] = "postgresql-fallback"
            };
        }

        private static bool MatchesSpecFilter(string? specsJson, string? transmission, string? fuelType, int? minSeats)
        {
            if (string.IsNullOrWhiteSpace(specsJson))
            {
                return false;
            }

            try
            {
                using var doc = JsonDocument.Parse(specsJson);
                var root = doc.RootElement;
                if (!string.IsNullOrWhiteSpace(transmission))
                {
                    var tr = root.TryGetProperty("transmission", out var trEl) ? trEl.GetString() : string.Empty;
                    if (!string.Equals(tr, transmission.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        return false;
                    }
                }
                if (!string.IsNullOrWhiteSpace(fuelType))
                {
                    var fl = root.TryGetProperty("fuelType", out var flEl) ? flEl.GetString() : string.Empty;
                    if (!string.Equals(fl, fuelType.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        return false;
                    }
                }
                if (minSeats.HasValue && minSeats.Value > 0)
                {
                    var seats = root.TryGetProperty("seats", out var stEl) && stEl.TryGetInt32(out var s) ? s : 5;
                    if (seats < minSeats.Value)
                    {
                        return false;
                    }
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        #endregion
    }
}
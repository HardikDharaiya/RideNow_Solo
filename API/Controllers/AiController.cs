using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using API.Filters;
using API.Services;
using Repositories.Models;

namespace API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "Admin")]
    [ServiceFilter(typeof(AuditLogFilter))]
    public class AiController : ControllerBase
    {
        #region Variable Declaration

        private readonly IAiInsightService _aiInsightService;

        #endregion

        #region Common

        public AiController(IAiInsightService aiInsightService)
        {
            _aiInsightService = aiInsightService;
        }

        #endregion

        #region Events

        [HttpGet("forecast/{categoryId:int}")]
        public async Task<IActionResult> GetForecast(int categoryId, [FromQuery] int horizonDays = 14)
        {
            var forecast = await _aiInsightService.GetDemandForecastAsync(categoryId, horizonDays);
            return Ok(ApiResponse<Dictionary<string, object?>>.Ok(forecast, MessageConstants.AiForecastLoaded));
        }

        [HttpPost("recommend/{categoryId:int}")]
        public async Task<IActionResult> GenerateRecommendation(int categoryId, [FromQuery] bool forceFallback = false)
        {
            var insight = await _aiInsightService.GeneratePricingRecommendationAsync(categoryId, forceFallback);
            return StatusCode(StatusCodes.Status201Created, ApiResponse<AiInsight>.Ok(insight, MessageConstants.AiRecommendationGenerated));
        }

        [HttpGet("insights")]
        public async Task<IActionResult> GetInsightsPaged(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 10,
            [FromQuery] int? categoryId = null,
            [FromQuery] string? status = null)
        {
            var paged = await _aiInsightService.GetInsightsPagedAsync(page, pageSize, categoryId, status);
            return Ok(ApiResponse<PagedResult<AiInsight>>.Ok(paged, MessageConstants.AiForecastLoaded));
        }

        [HttpPost("insights/{id:int}/decision")]
        public async Task<IActionResult> DecideInsight(int id, [FromBody] AiDecisionRequest request)
        {
            var adminUserId = GetClaimUserId();
            var updated = await _aiInsightService.DecideInsightAsync(id, adminUserId, request);
            var message = request.Accept
                ? MessageConstants.AiRecommendationAccepted
                : MessageConstants.AiRecommendationRejected;

            return Ok(ApiResponse<AiInsight>.Ok(updated, message));
        }

        #endregion

        #region Functions

        private int GetClaimUserId()
        {
            var claimValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(claimValue, out var userId) || userId <= 0)
            {
                throw new UnauthorizedAccessException(MessageConstants.UnauthorizedAccess);
            }

            return userId;
        }

        #endregion
    }
}
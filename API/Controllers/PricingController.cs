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
    [ServiceFilter(typeof(AuditLogFilter))]
    public class PricingController : ControllerBase
    {
        #region Variable Declaration

        private readonly IPricingService _pricingService;

        #endregion

        #region Common

        public PricingController(IPricingService pricingService)
        {
            _pricingService = pricingService;
        }

        #endregion

        #region Events

        [HttpPost("quote")]
        [AllowAnonymous]
        public async Task<IActionResult> CalculateQuote([FromBody] PriceQuoteRequest request)
        {
            var quote = await _pricingService.CalculatePriceQuoteAsync(request);
            return Ok(ApiResponse<PriceQuoteResult>.Ok(quote, MessageConstants.PriceQuoteCalculated));
        }

        [HttpGet("ratecards")]
        [AllowAnonymous]
        public async Task<IActionResult> GetRateCards()
        {
            var rateCards = await _pricingService.GetAllRateCardsAsync();
            return Ok(ApiResponse<List<RateCard>>.Ok(rateCards, MessageConstants.PriceQuoteCalculated));
        }

        [HttpPut("ratecards/{categoryId:int}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> UpdateRateCard(int categoryId, [FromBody] RateCard rateCard)
        {
            rateCard.CCategoryId = categoryId;
            var updated = await _pricingService.UpdateRateCardAsync(rateCard);
            if (!updated)
            {
                throw new NotFoundException(MessageConstants.CategoryNotFound);
            }

            return Ok(ApiResponse<RateCard>.Ok(rateCard, MessageConstants.RateCardUpdatedSuccess));
        }

        [HttpGet("rules")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> GetRulesPaged(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 10,
            [FromQuery] int? categoryId = null,
            [FromQuery] string? ruleType = null)
        {
            var paged = await _pricingService.GetPricingRulesPagedAsync(page, pageSize, categoryId, ruleType);
            return Ok(ApiResponse<PagedResult<PricingRule>>.Ok(paged, MessageConstants.PriceQuoteCalculated));
        }

        [HttpPost("rules")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> CreateRule([FromBody] PricingRule rule)
        {
            var newId = await _pricingService.CreatePricingRuleAsync(rule);
            rule.CPricingRuleId = newId;
            return StatusCode(StatusCodes.Status201Created, ApiResponse<PricingRule>.Ok(rule, MessageConstants.PricingRuleSavedSuccess));
        }

        [HttpPut("rules/{id:int}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> UpdateRule(int id, [FromBody] PricingRule rule)
        {
            rule.CPricingRuleId = id;
            var updated = await _pricingService.UpdatePricingRuleAsync(rule);
            if (!updated)
            {
                throw new NotFoundException(MessageConstants.ValidationSummaryError);
            }

            return Ok(ApiResponse<PricingRule>.Ok(rule, MessageConstants.PricingRuleUpdatedSuccess));
        }

        [HttpGet("promotions")]
        [AllowAnonymous]
        public async Task<IActionResult> GetPromotionsPaged(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 10,
            [FromQuery] bool? activeOnly = null)
        {
            var paged = await _pricingService.GetPromotionsPagedAsync(page, pageSize, activeOnly);
            return Ok(ApiResponse<PagedResult<Promotion>>.Ok(paged, MessageConstants.PriceQuoteCalculated));
        }

        [HttpPost("promotions")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> CreatePromotion([FromBody] Promotion promotion)
        {
            var newId = await _pricingService.CreatePromotionAsync(promotion);
            promotion.CPromotionId = newId;
            return StatusCode(StatusCodes.Status201Created, ApiResponse<Promotion>.Ok(promotion, MessageConstants.PromotionSavedSuccess));
        }

        [HttpPut("promotions/{id:int}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> UpdatePromotion(int id, [FromBody] Promotion promotion)
        {
            promotion.CPromotionId = id;
            var updated = await _pricingService.UpdatePromotionAsync(promotion);
            if (!updated)
            {
                throw new NotFoundException(MessageConstants.PromotionNotApplicable);
            }

            return Ok(ApiResponse<Promotion>.Ok(promotion, MessageConstants.PromotionSavedSuccess));
        }

        #endregion
    }
}
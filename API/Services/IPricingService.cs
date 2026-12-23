using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Repositories.Models;

namespace API.Services
{
    public interface IPricingService
    {
        #region Functions

        Task<PriceQuoteResult> CalculatePriceQuoteAsync(PriceQuoteRequest request);

        Task<List<RateCard>> GetAllRateCardsAsync();

        Task<bool> UpdateRateCardAsync(RateCard rateCard);

        Task<PagedResult<PricingRule>> GetPricingRulesPagedAsync(int page, int pageSize, int? categoryId, string? ruleType);

        Task<int> CreatePricingRuleAsync(PricingRule rule);

        Task<bool> UpdatePricingRuleAsync(PricingRule rule);

        Task<PagedResult<Promotion>> GetPromotionsPagedAsync(int page, int pageSize, bool? activeOnly);

        Task<int> CreatePromotionAsync(Promotion promotion);

        Task<bool> UpdatePromotionAsync(Promotion promotion);

        #endregion
    }
}
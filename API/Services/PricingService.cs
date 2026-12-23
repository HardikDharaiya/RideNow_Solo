using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Repositories.Interfaces;
using Repositories.Models;

namespace API.Services
{
    public class PricingService : IPricingService
    {
        #region Variable Declaration

        private const string CacheKeyRateCards = "cache:pricing:ratecards";
        private const string CacheKeyPolicies = "cache:policies:all";

        private readonly IPricingRepository _pricingRepository;
        private readonly IPolicyRepository _policyRepository;
        private readonly ICacheRepository? _cacheRepository;

        #endregion

        #region Common

        public PricingService(
            IPricingRepository pricingRepository,
            IPolicyRepository policyRepository,
            ICacheRepository? cacheRepository = null)
        {
            _pricingRepository = pricingRepository;
            _policyRepository = policyRepository;
            _cacheRepository = cacheRepository;
        }

        #endregion

        #region Functions

        public async Task<PriceQuoteResult> CalculatePriceQuoteAsync(PriceQuoteRequest request)
        {
            var pickupUtc = request.PickupTimestamp.Kind == DateTimeKind.Utc
                ? request.PickupTimestamp
                : request.PickupTimestamp.ToUniversalTime();
            var returnUtc = request.ReturnTimestamp.Kind == DateTimeKind.Utc
                ? request.ReturnTimestamp
                : request.ReturnTimestamp.ToUniversalTime();

            if (returnUtc <= pickupUtc)
            {
                throw new BusinessRuleException(MessageConstants.BookingDatesOutOfOrder, 400);
            }

            var maxRentalDays = await GetMaxRentalDaysPolicyAsync();
            var durationDays = Math.Ceiling((returnUtc - pickupUtc).TotalDays);
            if (durationDays > maxRentalDays)
            {
                throw new BusinessRuleException(MessageConstants.BookingDurationExceeded, 400);
            }

            if (!string.IsNullOrWhiteSpace(request.PromoCode))
            {
                var promo = await _pricingRepository.GetPromotionByCodeAsync(request.PromoCode.Trim());
                var nowUtc = DateTime.UtcNow;
                if (promo == null
                    || !promo.CIsActive
                    || nowUtc < promo.CValidFrom
                    || nowUtc > promo.CValidTo
                    || promo.CUsedCount >= promo.CUsageLimit)
                {
                    throw new BusinessRuleException(MessageConstants.PromotionNotApplicable, 400);
                }
            }

            var quote = await _pricingRepository.CalculatePriceQuoteAsync(request);

            if (!string.IsNullOrWhiteSpace(request.PromoCode) && quote.CPromotionId == null)
            {
                throw new BusinessRuleException(MessageConstants.PromotionNotApplicable, 400);
            }

            quote.CAppliedMultiplier = Math.Clamp(quote.CAppliedMultiplier, 0.50m, 2.50m);
            return quote;
        }

        public async Task<List<RateCard>> GetAllRateCardsAsync()
        {
            if (_cacheRepository != null)
            {
                var cached = await _cacheRepository.GetAsync<List<RateCard>>(CacheKeyRateCards);
                if (cached != null && cached.Count > 0)
                {
                    return cached;
                }
            }

            var rateCards = await _pricingRepository.GetAllRateCardsAsync();

            if (_cacheRepository != null)
            {
                await _cacheRepository.SetAsync(CacheKeyRateCards, rateCards, TimeSpan.FromMinutes(5));
            }

            return rateCards;
        }

        public async Task<bool> UpdateRateCardAsync(RateCard rateCard)
        {
            var updated = await _pricingRepository.UpdateRateCardAsync(rateCard);
            if (updated && _cacheRepository != null)
            {
                await _cacheRepository.RemoveAsync(CacheKeyRateCards);
            }

            return updated;
        }

        public async Task<PagedResult<PricingRule>> GetPricingRulesPagedAsync(int page, int pageSize, int? categoryId, string? ruleType)
        {
            return await _pricingRepository.GetPricingRulesPagedAsync(page, pageSize, categoryId, ruleType);
        }

        public async Task<int> CreatePricingRuleAsync(PricingRule rule)
        {
            ValidatePricingRuleDates(rule);
            rule.CMultiplier = Math.Clamp(rule.CMultiplier, 0.50m, 2.50m);
            return await _pricingRepository.CreatePricingRuleAsync(rule);
        }

        public async Task<bool> UpdatePricingRuleAsync(PricingRule rule)
        {
            ValidatePricingRuleDates(rule);
            rule.CMultiplier = Math.Clamp(rule.CMultiplier, 0.50m, 2.50m);
            return await _pricingRepository.UpdatePricingRuleAsync(rule);
        }

        public async Task<PagedResult<Promotion>> GetPromotionsPagedAsync(int page, int pageSize, bool? activeOnly)
        {
            return await _pricingRepository.GetPromotionsPagedAsync(page, pageSize, activeOnly);
        }

        public async Task<int> CreatePromotionAsync(Promotion promotion)
        {
            if (promotion.CValidTo <= promotion.CValidFrom)
            {
                throw new BusinessRuleException(MessageConstants.BookingDatesOutOfOrder, 400);
            }

            return await _pricingRepository.CreatePromotionAsync(promotion);
        }

        public async Task<bool> UpdatePromotionAsync(Promotion promotion)
        {
            if (promotion.CValidTo <= promotion.CValidFrom)
            {
                throw new BusinessRuleException(MessageConstants.BookingDatesOutOfOrder, 400);
            }

            return await _pricingRepository.UpdatePromotionAsync(promotion);
        }

        private async Task<int> GetMaxRentalDaysPolicyAsync()
        {
            var rawVal = await _policyRepository.GetValueByKeyAsync("MAX_RENTAL_DAYS");
            if (int.TryParse(rawVal, out var parsed) && parsed > 0)
            {
                return parsed;
            }

            return 90;
        }

        private static void ValidatePricingRuleDates(PricingRule rule)
        {
            if (rule.CStartDate.HasValue && rule.CEndDate.HasValue && rule.CEndDate.Value.Date < rule.CStartDate.Value.Date)
            {
                throw new BusinessRuleException(MessageConstants.BookingDatesOutOfOrder, 400);
            }
        }

        #endregion
    }
}
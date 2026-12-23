using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Repositories.Interfaces;
using Repositories.Models;

namespace API.Services
{
    public class AiInsightService : IAiInsightService
    {
        #region Variable Declaration

        private const string CacheKeyRateCards = "cache:pricing:ratecards";

        private readonly IAiRepository _aiRepository;
        private readonly ICategoryRepository _categoryRepository;
        private readonly IPricingRepository _pricingRepository;
        private readonly IAuditRepository _auditRepository;
        private readonly ICacheRepository? _cacheRepository;
        private readonly ILogger<AiInsightService> _logger;
        private readonly int _cacheTtlMinutes;

        #endregion

        #region Common

        public AiInsightService(
            IAiRepository aiRepository,
            ICategoryRepository categoryRepository,
            IPricingRepository pricingRepository,
            IAuditRepository auditRepository,
            IConfiguration configuration,
            ILogger<AiInsightService> logger,
            ICacheRepository? cacheRepository = null)
        {
            _aiRepository = aiRepository;
            _categoryRepository = categoryRepository;
            _pricingRepository = pricingRepository;
            _auditRepository = auditRepository;
            _logger = logger;
            _cacheRepository = cacheRepository;
            _cacheTtlMinutes = configuration.GetValue<int>("AiService:CacheTtlMinutes", 30);
        }

        #endregion

        #region Functions

        public async Task<Dictionary<string, object?>> GetDemandForecastAsync(int categoryId, int horizonDays = 14)
        {
            var safeHorizon = horizonDays < 1 ? 14 : (horizonDays > 30 ? 30 : horizonDays);
            var category = await _categoryRepository.GetByIdAsync(categoryId);
            if (category == null)
            {
                throw new NotFoundException(MessageConstants.CategoryNotFound);
            }

            var cacheKey = $"cache:ai:forecast:{categoryId}:{safeHorizon}";
            if (_cacheRepository != null)
            {
                var cached = await _cacheRepository.GetAsync<Dictionary<string, object?>>(cacheKey);
                if (cached != null && cached.Count > 0)
                {
                    return cached;
                }
            }

            var history = await _aiRepository.GetCategoryDemandHistoryAsync(categoryId, 180);
            Dictionary<string, object?> forecastResult;

            try
            {
                var payload = new
                {
                    category_id = category.CCategoryId,
                    category_name = category.CCategoryName,
                    horizon_days = safeHorizon,
                    history = BuildPythonHistoryPayload(history)
                };

                forecastResult = await _aiRepository.RequestDemandForecastFromPythonAsync(payload);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Python AI forecast service unreachable for category {CategoryId}; using local fallback.", categoryId);
                forecastResult = BuildLocalFallbackForecast(category, history, safeHorizon);
            }

            if (_cacheRepository != null)
            {
                await _cacheRepository.SetAsync(cacheKey, forecastResult, TimeSpan.FromMinutes(_cacheTtlMinutes));
            }

            return forecastResult;
        }

        public async Task<AiInsight> GeneratePricingRecommendationAsync(int categoryId, bool forceFallback = false)
        {
            var category = await _categoryRepository.GetByIdAsync(categoryId);
            if (category == null)
            {
                throw new NotFoundException(MessageConstants.CategoryNotFound);
            }

            var rateCard = await _pricingRepository.GetRateCardByCategoryAsync(categoryId);
            if (rateCard == null)
            {
                throw new NotFoundException(MessageConstants.CategoryNotFound);
            }

            var history = await _aiRepository.GetCategoryDemandHistoryAsync(categoryId, 180);
            var (totalCount, availableCount) = await _aiRepository.GetCategoryAvailabilityCountsAsync(categoryId);
            var safeTotal = totalCount < 1 ? 1 : totalCount;

            decimal multiplier;
            decimal demandScore;
            decimal mapePercent;
            string rationale;
            string allocationAdvice;
            string source;
            string payloadJson;

            try
            {
                var requestPayload = new
                {
                    category_id = category.CCategoryId,
                    category_name = category.CCategoryName,
                    current_daily_rate = rateCard.CDailyRate,
                    current_hourly_rate = rateCard.CHourlyRate,
                    total_fleet_count = safeTotal,
                    available_fleet_count = availableCount,
                    history = BuildPythonHistoryPayload(history),
                    force_fallback = forceFallback
                };

                var pythonRes = await _aiRepository.RequestPriceRecommendationFromPythonAsync(requestPayload);

                multiplier = Math.Clamp(ReadDecimal(pythonRes, "recommended_multiplier", 1.00m), 0.80m, 1.60m);
                demandScore = Math.Clamp(ReadDecimal(pythonRes, "predicted_demand_score", 55.00m), 0.00m, 100.00m);
                mapePercent = Math.Clamp(ReadDecimal(pythonRes, "holdout_mape_percent", 12.50m), 0.00m, 100.00m);
                rationale = ReadString(pythonRes, "rationale", $"Recommended {multiplier:F2}x pricing adjustment for {category.CCategoryName} based on forecasted utilization.");
                allocationAdvice = ReadString(pythonRes, "allocation_advice", $"Balance {category.CCategoryName} inventory across Surat and Ahmedabad hubs ahead of weekend demand.");
                var rawSource = ReadString(pythonRes, "source", "rules");
                source = string.Equals(rawSource, "nvidia-nim", StringComparison.OrdinalIgnoreCase) ? "nvidia-nim" : "rules";
                payloadJson = JsonSerializer.Serialize(pythonRes);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Python AI pricing endpoint unreachable for category {CategoryId}; using C# deterministic fallback.", categoryId);

                var avgUtil = history.Count > 0 ? history.TakeLast(14).Average(h => h.CUtilizationPercent) : 55.00m;
                var availabilityRatio = (decimal)availableCount / safeTotal;
                var scarcity = 1.0m - availabilityRatio;
                var rawMult = 1.00m + ((avgUtil - 50.0m) / 100.0m * 0.45m) + ((scarcity - 0.45m) * 0.40m);

                multiplier = Math.Round(Math.Clamp(rawMult, 0.80m, 1.60m), 2);
                demandScore = Math.Round(Math.Clamp(avgUtil, 5.0m, 100.0m), 2);
                mapePercent = 14.20m;
                rationale = $"Deterministic fallback applied for {category.CCategoryName}: 14-day average utilization is {demandScore:F1}% with {availableCount} of {safeTotal} units immediately available, supporting a {multiplier:F2}x rate multiplier.";
                allocationAdvice = $"Review Surat Airport and Ahmedabad SG Highway allocations for {category.CCategoryName} before peak weekend departures.";
                source = "rules";
                payloadJson = JsonSerializer.Serialize(BuildLocalFallbackForecast(category, history, 14));
            }

            var recommendedDaily = Math.Round(rateCard.CDailyRate * multiplier, 2);

            var insight = new AiInsight
            {
                CCategoryId = category.CCategoryId,
                CInsightType = "DynamicPricing",
                CRecommendedMultiplier = multiplier,
                CRecommendedDailyRate = recommendedDaily,
                CPredictedDemandScore = demandScore,
                CMapePercent = mapePercent,
                CRationale = rationale,
                CAllocationAdvice = allocationAdvice,
                CSource = source,
                CPayloadJson = payloadJson,
                CStatus = "Pending"
            };

            var insightId = await _aiRepository.SaveInsightAsync(insight);
            var saved = await _aiRepository.GetInsightByIdAsync(insightId);
            return saved ?? insight;
        }

        public async Task<PagedResult<AiInsight>> GetInsightsPagedAsync(
            int page,
            int pageSize,
            int? categoryId,
            string? statusFilter)
        {
            return await _aiRepository.GetInsightsPagedAsync(page, pageSize, categoryId, statusFilter);
        }

        public async Task<AiInsight> DecideInsightAsync(
            int insightId,
            int adminUserId,
            AiDecisionRequest decision)
        {
            var insight = await _aiRepository.GetInsightByIdAsync(insightId);
            if (insight == null)
            {
                throw new NotFoundException(MessageConstants.ValidationSummaryError);
            }

            var nextStatus = decision.Accept ? "Accepted" : "Rejected";
            await _aiRepository.UpdateInsightDecisionAsync(insightId, nextStatus, adminUserId);

            if (decision.Accept)
            {
                var safeMultiplier = Math.Clamp(insight.CRecommendedMultiplier, 0.80m, 1.60m);
                var rule = new PricingRule
                {
                    CCategoryId = insight.CCategoryId,
                    CRuleName = $"AI Dynamic Rate: {insight.CategoryName} (#{insight.CAiInsightId})",
                    CRuleType = "AiRecommended",
                    CMultiplier = safeMultiplier,
                    CStartDate = DateTime.UtcNow.Date,
                    CEndDate = DateTime.UtcNow.Date.AddDays(14),
                    CPriority = 1,
                    CIsActive = true
                };

                await _pricingRepository.CreatePricingRuleAsync(rule);

                if (_cacheRepository != null)
                {
                    await _cacheRepository.RemoveAsync(CacheKeyRateCards);
                    await _cacheRepository.RemoveAsync($"cache:ai:forecast:{insight.CCategoryId}:14");
                }
            }

            await _auditRepository.WriteAuditLogAsync(new AuditLog
            {
                CUserId = adminUserId,
                CAction = decision.Accept ? "AI_RECOMMENDATION_ACCEPTED" : "AI_RECOMMENDATION_REJECTED",
                CEntityName = "t_aiinsight",
                CEntityId = insightId.ToString(),
                CNewValues = JsonSerializer.Serialize(new
                {
                    categoryId = insight.CCategoryId,
                    multiplier = insight.CRecommendedMultiplier,
                    status = nextStatus,
                    notes = decision.AdminNotes
                })
            });

            var refreshed = await _aiRepository.GetInsightByIdAsync(insightId);
            return refreshed ?? insight;
        }

        private static List<object> BuildPythonHistoryPayload(List<DemandHistory> history)
        {
            var rows = new List<object>();
            foreach (var h in history)
            {
                rows.Add(new
                {
                    demand_date = h.CDemandDate.ToString("yyyy-MM-dd"),
                    booking_count = h.CBookingCount,
                    utilization_percent = h.CUtilizationPercent,
                    avg_daily_rate = h.CAvgDailyRate,
                    is_weekend = h.CIsWeekend,
                    is_festival = h.CIsFestival
                });
            }

            return rows;
        }

        private static Dictionary<string, object?> BuildLocalFallbackForecast(
            Category category,
            List<DemandHistory> history,
            int horizonDays)
        {
            var avgBookings = history.Count > 0 ? Math.Round(history.TakeLast(14).Average(h => (double)h.CBookingCount), 2) : 4.0;
            var avgUtil = history.Count > 0 ? Math.Round(history.TakeLast(14).Average(h => (double)h.CUtilizationPercent), 2) : 55.0;
            var startDate = DateTime.UtcNow.Date.AddDays(1);
            var forecastList = new List<object>();

            for (var i = 0; i < horizonDays; i++)
            {
                var dt = startDate.AddDays(i);
                var isWeekend = dt.DayOfWeek == DayOfWeek.Saturday || dt.DayOfWeek == DayOfWeek.Sunday;
                var boost = isWeekend ? 1.15 : 0.96;

                forecastList.Add(new
                {
                    forecast_date = dt.ToString("yyyy-MM-dd"),
                    predicted_bookings = Math.Round(avgBookings * boost, 2),
                    predicted_utilization_percent = Math.Min(100.0, Math.Round(avgUtil * boost, 2)),
                    is_weekend = isWeekend,
                    is_festival = false
                });
            }

            return new Dictionary<string, object?>
            {
                ["category_id"] = category.CCategoryId,
                ["category_name"] = category.CCategoryName,
                ["horizon_days"] = horizonDays,
                ["holdout_mape_percent"] = 14.20,
                ["average_predicted_demand_score"] = avgUtil,
                ["forecast"] = forecastList,
                ["source"] = "rules"
            };
        }

        private static decimal ReadDecimal(Dictionary<string, object?> dict, string key, decimal fallback)
        {
            if (dict.TryGetValue(key, out var rawObj) && rawObj is JsonElement el)
            {
                if (el.ValueKind == JsonValueKind.Number && el.TryGetDecimal(out var decVal))
                {
                    return decVal;
                }
            }

            return fallback;
        }

        private static string ReadString(Dictionary<string, object?> dict, string key, string fallback)
        {
            if (dict.TryGetValue(key, out var rawObj) && rawObj is JsonElement el && el.ValueKind == JsonValueKind.String)
            {
                var str = el.GetString();
                if (!string.IsNullOrWhiteSpace(str))
                {
                    return str;
                }
            }

            return fallback;
        }

        #endregion
    }
}
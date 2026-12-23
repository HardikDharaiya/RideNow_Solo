using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Repositories.Models;

namespace API.Services
{
    public interface IAiInsightService
    {
        #region Functions

        Task<Dictionary<string, object?>> GetDemandForecastAsync(int categoryId, int horizonDays = 14);

        Task<AiInsight> GeneratePricingRecommendationAsync(int categoryId, bool forceFallback = false);

        Task<PagedResult<AiInsight>> GetInsightsPagedAsync(int page, int pageSize, int? categoryId, string? statusFilter);

        Task<AiInsight> DecideInsightAsync(int insightId, int adminUserId, AiDecisionRequest decision);

        #endregion
    }
}
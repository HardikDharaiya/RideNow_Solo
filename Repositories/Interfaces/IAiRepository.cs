using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Repositories.Models;

namespace Repositories.Interfaces
{
    public interface IAiRepository
    {
        #region Functions

        Task<List<DemandHistory>> GetCategoryDemandHistoryAsync(int categoryId, int days = 180);

        Task<(int TotalCount, int AvailableCount)> GetCategoryAvailabilityCountsAsync(int categoryId);

        Task<Dictionary<string, object?>> RequestDemandForecastFromPythonAsync(object payload);

        Task<Dictionary<string, object?>> RequestPriceRecommendationFromPythonAsync(object payload);

        Task<int> SaveInsightAsync(AiInsight insight);

        Task<AiInsight?> GetInsightByIdAsync(int insightId);

        Task<PagedResult<AiInsight>> GetInsightsPagedAsync(int page, int pageSize, int? categoryId, string? statusFilter);

        Task<bool> UpdateInsightDecisionAsync(int insightId, string newStatus, int adminUserId);

        #endregion
    }
}
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Repositories.Interfaces
{
    public interface IReportRepository
    {
        #region Functions

        Task<Dictionary<string, object?>> GetKpiCountsAsync();

        Task<List<Dictionary<string, object?>>> GetMonthlyRevenueTrendAsync(int months = 12);

        Task<List<Dictionary<string, object?>>> GetCategoryUtilizationBreakdownAsync();

        Task<List<Dictionary<string, object?>>> GetRevenueRollupReportAsync(DateTime startDate, DateTime endDate);

        Task<List<Dictionary<string, object?>>> GetUtilizationCubeReportAsync();

        Task<List<Dictionary<string, object?>>> GetOperatingCostGroupingSetsReportAsync(DateTime startDate, DateTime endDate);

        #endregion
    }
}
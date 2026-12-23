using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Repositories.Interfaces;
using Repositories.Models;

namespace API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "Admin")]
    public class ReportController : ControllerBase
    {
        #region Variable Declaration

        private readonly IReportRepository _reportRepository;

        #endregion

        #region Common

        public ReportController(IReportRepository reportRepository)
        {
            _reportRepository = reportRepository;
        }

        #endregion

        #region Events

        [HttpGet("revenue")]
        public async Task<IActionResult> GetRevenueRollup(
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null)
        {
            var (safeStart, safeEnd) = ResolveDateWindow(startDate, endDate);
            var rows = await _reportRepository.GetRevenueRollupReportAsync(safeStart, safeEnd);
            return Ok(ApiResponse<List<Dictionary<string, object?>>>.Ok(rows, MessageConstants.ReportDataLoaded));
        }

        [HttpGet("utilization")]
        public async Task<IActionResult> GetUtilizationCube()
        {
            var rows = await _reportRepository.GetUtilizationCubeReportAsync();
            return Ok(ApiResponse<List<Dictionary<string, object?>>>.Ok(rows, MessageConstants.ReportDataLoaded));
        }

        [HttpGet("operating-cost")]
        public async Task<IActionResult> GetOperatingCostGroupingSets(
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null)
        {
            var (safeStart, safeEnd) = ResolveDateWindow(startDate, endDate);
            var rows = await _reportRepository.GetOperatingCostGroupingSetsReportAsync(safeStart, safeEnd);
            return Ok(ApiResponse<List<Dictionary<string, object?>>>.Ok(rows, MessageConstants.ReportDataLoaded));
        }

        [HttpGet("export-csv")]
        public async Task<IActionResult> ExportCsv(
            [FromQuery] string reportType = "revenue",
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null)
        {
            var (safeStart, safeEnd) = ResolveDateWindow(startDate, endDate);
            var normalizedType = string.IsNullOrWhiteSpace(reportType) ? "revenue" : reportType.Trim().ToLowerInvariant();

            string csvContent;
            string filePrefix;

            if (normalizedType == "utilization")
            {
                var rows = await _reportRepository.GetUtilizationCubeReportAsync();
                csvContent = BuildCsv(
                    new[] { "City", "Category", "Vehicles", "Bookings", "RentedHours", "NetRevenueINR", "IsSubtotal" },
                    new[] { "city", "categoryName", "vehicleCount", "bookingCount", "rentedHours", "netRevenue", "isSubtotal" },
                    rows);
                filePrefix = "utilization_cube";
            }
            else if (normalizedType == "cost")
            {
                var rows = await _reportRepository.GetOperatingCostGroupingSetsReportAsync(safeStart, safeEnd);
                csvContent = BuildCsv(
                    new[] { "Category", "JobType", "JobCount", "TotalCostINR", "AvgJobCostINR", "IsSubtotal" },
                    new[] { "categoryName", "jobType", "jobCount", "totalCost", "avgJobCost", "isSubtotal" },
                    rows);
                filePrefix = "operating_cost";
            }
            else
            {
                var rows = await _reportRepository.GetRevenueRollupReportAsync(safeStart, safeEnd);
                csvContent = BuildCsv(
                    new[] { "Category", "Month", "Bookings", "GrossRentalINR", "DiscountsINR", "GstINR", "NetRevenueINR", "IsSubtotal" },
                    new[] { "categoryName", "revenueMonth", "bookingCount", "grossRental", "totalDiscounts", "totalGst", "netRevenue", "isSubtotal" },
                    rows);
                filePrefix = "revenue_rollup";
            }

            var bytes = Encoding.UTF8.GetBytes(csvContent);
            var fileName = $"ridenow_{filePrefix}_{DateTime.UtcNow:yyyyMMdd}.csv";
            return File(bytes, "text/csv; charset=utf-8", fileName);
        }

        #endregion

        #region Functions

        private static (DateTime Start, DateTime End) ResolveDateWindow(DateTime? startDate, DateTime? endDate)
        {
            var safeEnd = endDate?.Date ?? DateTime.UtcNow.Date;
            var safeStart = startDate?.Date ?? safeEnd.AddMonths(-24);
            if (safeStart > safeEnd)
            {
                safeStart = safeEnd.AddMonths(-12);
            }

            return (safeStart, safeEnd);
        }

        private static string BuildCsv(
            string[] headers,
            string[] keys,
            List<Dictionary<string, object?>> rows)
        {
            var sb = new StringBuilder();
            sb.AppendLine(string.Join(",", headers));

            foreach (var row in rows)
            {
                var cells = new string[keys.Length];
                for (var i = 0; i < keys.Length; i++)
                {
                    var rawVal = row.TryGetValue(keys[i], out var val) && val != null
                        ? Convert.ToString(val, CultureInfo.InvariantCulture) ?? string.Empty
                        : string.Empty;
                    cells[i] = SanitizeAndQuoteCsvCell(rawVal);
                }

                sb.AppendLine(string.Join(",", cells));
            }

            return sb.ToString();
        }

        private static string SanitizeAndQuoteCsvCell(string value)
        {
            var cleaned = value.Replace("\r", " ").Replace("\n", " ").Trim();
            while (cleaned.Length > 0 && (cleaned[0] == '=' || cleaned[0] == '+' || cleaned[0] == '-' || cleaned[0] == '@' || cleaned[0] == '\t'))
            {
                cleaned = cleaned.Substring(1).TrimStart();
            }

            var escaped = cleaned.Replace("\"", "\"\"");
            if (escaped.Contains(',') || escaped.Contains('"'))
            {
                return $"\"{escaped}\"";
            }

            return escaped;
        }

        #endregion
    }
}
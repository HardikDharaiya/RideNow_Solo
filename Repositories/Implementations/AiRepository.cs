using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Npgsql;
using NpgsqlTypes;
using Repositories.Interfaces;
using Repositories.Models;

namespace Repositories.Implementations
{
    public class AiRepository : IAiRepository
    {
        #region Variable Declaration

        private readonly HttpClient _httpClient;
        private readonly string _connectionString;
        private readonly ILogger<AiRepository> _logger;

        #endregion

        #region Common

        public AiRepository(
            HttpClient httpClient,
            IConfiguration configuration,
            ILogger<AiRepository> logger)
        {
            _httpClient = httpClient;
            _connectionString = configuration.GetConnectionString("DefaultConnection") ?? string.Empty;
            _logger = logger;

            var aiBaseUrl = configuration["AiService:BaseUrl"] ?? "http://127.0.0.1:8001";
            if (_httpClient.BaseAddress == null)
            {
                _httpClient.BaseAddress = new Uri(aiBaseUrl.TrimEnd('/'));
            }
        }

        #endregion

        #region Functions

        public async Task<List<DemandHistory>> GetCategoryDemandHistoryAsync(int categoryId, int days = 180)
        {
            var safeDays = days < 14 ? 90 : (days > 730 ? 730 : days);

            const string sql = @"
                SELECT
                    dh.c_demandhistoryid,
                    dh.c_categoryid,
                    dh.c_demanddate,
                    dh.c_bookingcount,
                    dh.c_utilizationpercent,
                    dh.c_avgdailyrate,
                    dh.c_isweekend,
                    dh.c_isfestival,
                    c.c_categoryname
                FROM t_demandhistory AS dh
                INNER JOIN t_category AS c
                    ON dh.c_categoryid = c.c_categoryid
                WHERE (dh.c_categoryid = @categoryId)
                ORDER BY dh.c_demanddate DESC
                LIMIT @daysLimit;";

            var list = new List<DemandHistory>();
            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@categoryId", categoryId);
            cmd.Parameters.AddWithValue("@daysLimit", safeDays);

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(new DemandHistory
                {
                    CDemandHistoryId = reader.GetInt32(0),
                    CCategoryId = reader.GetInt32(1),
                    CDemandDate = reader.GetFieldValue<DateTime>(2),
                    CBookingCount = reader.GetInt32(3),
                    CUtilizationPercent = reader.GetDecimal(4),
                    CAvgDailyRate = reader.GetDecimal(5),
                    CIsWeekend = reader.GetBoolean(6),
                    CIsFestival = reader.GetBoolean(7),
                    CategoryName = reader.GetString(8)
                });
            }

            list.Reverse();
            return list;
        }

        public async Task<(int TotalCount, int AvailableCount)> GetCategoryAvailabilityCountsAsync(int categoryId)
        {
            const string sql = @"
                SELECT
                    COUNT(v.c_vehicleid)::INTEGER AS c_totalcount,
                    COUNT(v.c_vehicleid) FILTER (WHERE (v.c_status = 'Available'))::INTEGER AS c_availablecount
                FROM t_vehicle AS v
                WHERE (v.c_categoryid = @categoryId AND v.c_isactive = TRUE);";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@categoryId", categoryId);

            await using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return (reader.GetInt32(0), reader.GetInt32(1));
            }

            return (0, 0);
        }

        public async Task<Dictionary<string, object?>> RequestDemandForecastFromPythonAsync(object payload)
        {
            return await PostToPythonServiceAsync("/demand/forecast", payload);
        }

        public async Task<Dictionary<string, object?>> RequestPriceRecommendationFromPythonAsync(object payload)
        {
            return await PostToPythonServiceAsync("/price/recommend", payload);
        }

        public async Task<int> SaveInsightAsync(AiInsight insight)
        {
            const string sql = @"
                INSERT INTO t_aiinsight
                (
                    c_categoryid,
                    c_insighttype,
                    c_recommendedmultiplier,
                    c_recommendeddailyrate,
                    c_predicteddemandscore,
                    c_mapepercent,
                    c_rationale,
                    c_allocationadvice,
                    c_source,
                    c_payloadjson,
                    c_status,
                    c_createdat
                )
                VALUES
                (
                    @categoryId,
                    @insightType,
                    @multiplier,
                    @dailyRate,
                    @demandScore,
                    @mapePercent,
                    @rationale,
                    @allocationAdvice,
                    @source,
                    @payloadJson,
                    'Pending',
                    CURRENT_TIMESTAMP
                )
                RETURNING c_aiinsightid;";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);

            var clampedMult = Math.Clamp(insight.CRecommendedMultiplier, 0.80m, 1.60m);

            cmd.Parameters.AddWithValue("@categoryId", insight.CCategoryId);
            cmd.Parameters.AddWithValue("@insightType", string.IsNullOrWhiteSpace(insight.CInsightType) ? "DynamicPricing" : insight.CInsightType.Trim());
            cmd.Parameters.AddWithValue("@multiplier", clampedMult);
            cmd.Parameters.AddWithValue("@dailyRate", Math.Max(0m, insight.CRecommendedDailyRate));
            cmd.Parameters.AddWithValue("@demandScore", Math.Clamp(insight.CPredictedDemandScore, 0m, 100m));
            cmd.Parameters.AddWithValue("@mapePercent", Math.Clamp(insight.CMapePercent, 0m, 100m));
            cmd.Parameters.AddWithValue("@rationale", insight.CRationale.Trim());
            cmd.Parameters.AddWithValue("@allocationAdvice", insight.CAllocationAdvice.Trim());
            cmd.Parameters.AddWithValue("@source", string.Equals(insight.CSource, "nvidia-nim", StringComparison.OrdinalIgnoreCase) ? "nvidia-nim" : "rules");
            cmd.Parameters.Add(new NpgsqlParameter("@payloadJson", NpgsqlDbType.Jsonb)
            {
                Value = string.IsNullOrWhiteSpace(insight.CPayloadJson) ? "{}" : insight.CPayloadJson
            });

            var scalar = await cmd.ExecuteScalarAsync();
            return Convert.ToInt32(scalar);
        }

        public async Task<AiInsight?> GetInsightByIdAsync(int insightId)
        {
            const string sql = @"
                SELECT
                    ai.c_aiinsightid,
                    ai.c_categoryid,
                    ai.c_insighttype,
                    ai.c_recommendedmultiplier,
                    ai.c_recommendeddailyrate,
                    ai.c_predicteddemandscore,
                    ai.c_mapepercent,
                    ai.c_rationale,
                    ai.c_allocationadvice,
                    ai.c_source,
                    ai.c_payloadjson::TEXT,
                    ai.c_status,
                    ai.c_decidedbyuserid,
                    ai.c_decidedat,
                    ai.c_createdat,
                    c.c_categoryname,
                    r.c_dailyrate,
                    u.c_fullname
                FROM t_aiinsight AS ai
                INNER JOIN t_category AS c
                    ON ai.c_categoryid = c.c_categoryid
                INNER JOIN t_ratecard AS r
                    ON c.c_categoryid = r.c_categoryid
                LEFT JOIN t_user AS u
                    ON ai.c_decidedbyuserid = u.c_userid
                WHERE (ai.c_aiinsightid = @insightId)
                LIMIT 1;";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@insightId", insightId);

            await using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return MapInsight(reader);
            }

            return null;
        }

        public async Task<PagedResult<AiInsight>> GetInsightsPagedAsync(
            int page,
            int pageSize,
            int? categoryId,
            string? statusFilter)
        {
            var safePage = page < 1 ? 1 : page;
            var safeSize = pageSize < 1 ? 10 : (pageSize > 100 ? 100 : pageSize);
            var offset = (safePage - 1) * safeSize;
            var cleanStatus = string.IsNullOrWhiteSpace(statusFilter) ? null : statusFilter.Trim();

            const string countSql = @"
                SELECT COUNT(ai.c_aiinsightid)
                FROM t_aiinsight AS ai
                WHERE (@categoryId IS NULL OR ai.c_categoryid = @categoryId)
                  AND (@statusFilter IS NULL OR ai.c_status = @statusFilter);";

            const string dataSql = @"
                SELECT
                    ai.c_aiinsightid,
                    ai.c_categoryid,
                    ai.c_insighttype,
                    ai.c_recommendedmultiplier,
                    ai.c_recommendeddailyrate,
                    ai.c_predicteddemandscore,
                    ai.c_mapepercent,
                    ai.c_rationale,
                    ai.c_allocationadvice,
                    ai.c_source,
                    ai.c_payloadjson::TEXT,
                    ai.c_status,
                    ai.c_decidedbyuserid,
                    ai.c_decidedat,
                    ai.c_createdat,
                    c.c_categoryname,
                    r.c_dailyrate,
                    u.c_fullname
                FROM t_aiinsight AS ai
                INNER JOIN t_category AS c
                    ON ai.c_categoryid = c.c_categoryid
                INNER JOIN t_ratecard AS r
                    ON c.c_categoryid = r.c_categoryid
                LEFT JOIN t_user AS u
                    ON ai.c_decidedbyuserid = u.c_userid
                WHERE (@categoryId IS NULL OR ai.c_categoryid = @categoryId)
                  AND (@statusFilter IS NULL OR ai.c_status = @statusFilter)
                ORDER BY ai.c_createdat DESC, ai.c_aiinsightid DESC
                LIMIT @limit OFFSET @offset;";

            var items = new List<AiInsight>();
            var total = 0;

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();

            await using (var countCmd = new NpgsqlCommand(countSql, conn))
            {
                countCmd.Parameters.Add(new NpgsqlParameter("@categoryId", NpgsqlDbType.Integer) { Value = (object?)categoryId ?? DBNull.Value });
                countCmd.Parameters.Add(new NpgsqlParameter("@statusFilter", NpgsqlDbType.Varchar) { Value = (object?)cleanStatus ?? DBNull.Value });
                var scalar = await countCmd.ExecuteScalarAsync();
                total = Convert.ToInt32(scalar);
            }

            await using (var dataCmd = new NpgsqlCommand(dataSql, conn))
            {
                dataCmd.Parameters.Add(new NpgsqlParameter("@categoryId", NpgsqlDbType.Integer) { Value = (object?)categoryId ?? DBNull.Value });
                dataCmd.Parameters.Add(new NpgsqlParameter("@statusFilter", NpgsqlDbType.Varchar) { Value = (object?)cleanStatus ?? DBNull.Value });
                dataCmd.Parameters.AddWithValue("@limit", safeSize);
                dataCmd.Parameters.AddWithValue("@offset", offset);

                await using var reader = await dataCmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    items.Add(MapInsight(reader));
                }
            }

            return new PagedResult<AiInsight>(items, total, safePage, safeSize);
        }

        public async Task<bool> UpdateInsightDecisionAsync(int insightId, string newStatus, int adminUserId)
        {
            const string sql = @"
                UPDATE t_aiinsight
                SET
                    c_status = @newStatus,
                    c_decidedbyuserid = @adminUserId,
                    c_decidedat = CURRENT_TIMESTAMP
                WHERE (c_aiinsightid = @insightId);";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@insightId", insightId);
            cmd.Parameters.AddWithValue("@newStatus", newStatus.Trim());
            cmd.Parameters.AddWithValue("@adminUserId", adminUserId);

            var affected = await cmd.ExecuteNonQueryAsync();
            return affected > 0;
        }

        private async Task<Dictionary<string, object?>> PostToPythonServiceAsync(string relativePath, object payload)
        {
            var json = JsonSerializer.Serialize(payload);
            var content = new StringContent(json, Encoding.UTF8, "application/json");
            var response = await _httpClient.PostAsync(relativePath, content);
            response.EnsureSuccessStatusCode();

            var body = await response.Content.ReadAsStringAsync();
            var parsed = JsonSerializer.Deserialize<Dictionary<string, object?>>(body);
            return parsed ?? new Dictionary<string, object?>();
        }

        private static AiInsight MapInsight(NpgsqlDataReader reader)
        {
            return new AiInsight
            {
                CAiInsightId = reader.GetInt32(0),
                CCategoryId = reader.GetInt32(1),
                CInsightType = reader.GetString(2),
                CRecommendedMultiplier = reader.GetDecimal(3),
                CRecommendedDailyRate = reader.GetDecimal(4),
                CPredictedDemandScore = reader.GetDecimal(5),
                CMapePercent = reader.GetDecimal(6),
                CRationale = reader.GetString(7),
                CAllocationAdvice = reader.GetString(8),
                CSource = reader.GetString(9),
                CPayloadJson = reader.GetString(10),
                CStatus = reader.GetString(11),
                CDecidedByUserId = reader.IsDBNull(12) ? null : reader.GetInt32(12),
                CDecidedAt = reader.IsDBNull(13) ? null : reader.GetFieldValue<DateTime>(13),
                CCreatedAt = reader.GetFieldValue<DateTime>(14),
                CategoryName = reader.GetString(15),
                CurrentBaseDailyRate = reader.GetDecimal(16),
                DecidedByAdminName = reader.IsDBNull(17) ? null : reader.GetString(17)
            };
        }

        #endregion
    }
}
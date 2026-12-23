using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Npgsql;
using NpgsqlTypes;
using Repositories.Interfaces;
using Repositories.Models;

namespace Repositories.Implementations
{
    public class PricingRepository : IPricingRepository
    {
        #region Variable Declaration

        private readonly string _connectionString;

        #endregion

        #region Common

        public PricingRepository(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") ?? string.Empty;
        }

        #endregion

        #region Functions

        public async Task<PriceQuoteResult> CalculatePriceQuoteAsync(PriceQuoteRequest request)
        {
            const string sql = @"
                SELECT
                    q.c_durationhours,
                    q.c_durationdays,
                    q.c_baserate,
                    q.c_appliedmultiplier,
                    q.c_adjustedbaserate,
                    q.c_extrasamount,
                    q.c_promotionid,
                    q.c_discountamount,
                    q.c_taxableamount,
                    q.c_cgstamount,
                    q.c_sgstamount,
                    q.c_gstamount,
                    q.c_depositamount,
                    q.c_totalamount,
                    q.c_blockend
                FROM fn_price_quote(
                    @vehicleId,
                    @pickupUtc,
                    @returnUtc,
                    @rentalType,
                    @promoCode,
                    @extrasAmount
                ) AS q;";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);

            var pickupUtc = request.PickupTimestamp.Kind == DateTimeKind.Utc
                ? request.PickupTimestamp
                : request.PickupTimestamp.ToUniversalTime();
            var returnUtc = request.ReturnTimestamp.Kind == DateTimeKind.Utc
                ? request.ReturnTimestamp
                : request.ReturnTimestamp.ToUniversalTime();

            cmd.Parameters.AddWithValue("@vehicleId", request.VehicleId);
            cmd.Parameters.Add(new NpgsqlParameter("@pickupUtc", NpgsqlDbType.TimestampTz) { Value = pickupUtc });
            cmd.Parameters.Add(new NpgsqlParameter("@returnUtc", NpgsqlDbType.TimestampTz) { Value = returnUtc });
            cmd.Parameters.AddWithValue("@rentalType", string.IsNullOrWhiteSpace(request.RentalType) ? "Daily" : request.RentalType.Trim());
            cmd.Parameters.Add(new NpgsqlParameter("@promoCode", NpgsqlDbType.Varchar)
            {
                Value = string.IsNullOrWhiteSpace(request.PromoCode) ? DBNull.Value : request.PromoCode.Trim().ToUpperInvariant()
            });
            cmd.Parameters.AddWithValue("@extrasAmount", request.ExtrasAmount < 0m ? 0m : request.ExtrasAmount);

            await using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return new PriceQuoteResult
                {
                    CDurationHours = reader.GetDecimal(0),
                    CDurationDays = reader.GetInt32(1),
                    CBaseRate = reader.GetDecimal(2),
                    CAppliedMultiplier = reader.GetDecimal(3),
                    CAdjustedBaseRate = reader.GetDecimal(4),
                    CExtrasAmount = reader.GetDecimal(5),
                    CPromotionId = reader.IsDBNull(6) ? null : reader.GetInt32(6),
                    CDiscountAmount = reader.GetDecimal(7),
                    CTaxableAmount = reader.GetDecimal(8),
                    CCgstAmount = reader.GetDecimal(9),
                    CSgstAmount = reader.GetDecimal(10),
                    CGstAmount = reader.GetDecimal(11),
                    CDepositAmount = reader.GetDecimal(12),
                    CTotalAmount = reader.GetDecimal(13),
                    CBlockEnd = reader.GetFieldValue<DateTime>(14)
                };
            }

            throw new NotFoundException(MessageConstants.VehicleNotFound);
        }

        public async Task<List<RateCard>> GetAllRateCardsAsync()
        {
            const string sql = @"
                SELECT
                    r.c_ratecardid,
                    r.c_categoryid,
                    r.c_hourlyrate,
                    r.c_dailyrate,
                    r.c_weeklyrate,
                    r.c_extrakmrate,
                    r.c_includedkmperday,
                    r.c_updatedat,
                    c.c_categoryname
                FROM t_ratecard AS r
                INNER JOIN t_category AS c
                    ON r.c_categoryid = c.c_categoryid
                WHERE (c.c_isactive = TRUE)
                ORDER BY r.c_categoryid ASC;";

            var list = new List<RateCard>();
            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(MapRateCard(reader));
            }

            return list;
        }

        public async Task<RateCard?> GetRateCardByCategoryAsync(int categoryId)
        {
            const string sql = @"
                SELECT
                    r.c_ratecardid,
                    r.c_categoryid,
                    r.c_hourlyrate,
                    r.c_dailyrate,
                    r.c_weeklyrate,
                    r.c_extrakmrate,
                    r.c_includedkmperday,
                    r.c_updatedat,
                    c.c_categoryname
                FROM t_ratecard AS r
                INNER JOIN t_category AS c
                    ON r.c_categoryid = c.c_categoryid
                WHERE (r.c_categoryid = @categoryId)
                LIMIT 1;";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@categoryId", categoryId);
            await using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return MapRateCard(reader);
            }

            return null;
        }

        public async Task<bool> UpdateRateCardAsync(RateCard rateCard)
        {
            const string sql = @"
                UPDATE t_ratecard
                SET
                    c_hourlyrate = @hourlyRate,
                    c_dailyrate = @dailyRate,
                    c_weeklyrate = @weeklyRate,
                    c_extrakmrate = @extraKmRate,
                    c_includedkmperday = @includedKmPerDay,
                    c_updatedat = CURRENT_TIMESTAMP
                WHERE (c_categoryid = @categoryId OR c_ratecardid = @rateCardId);";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@rateCardId", rateCard.CRateCardId);
            cmd.Parameters.AddWithValue("@categoryId", rateCard.CCategoryId);
            cmd.Parameters.AddWithValue("@hourlyRate", rateCard.CHourlyRate);
            cmd.Parameters.AddWithValue("@dailyRate", rateCard.CDailyRate);
            cmd.Parameters.AddWithValue("@weeklyRate", rateCard.CWeeklyRate);
            cmd.Parameters.AddWithValue("@extraKmRate", rateCard.CExtraKmRate);
            cmd.Parameters.AddWithValue("@includedKmPerDay", rateCard.CIncludedKmPerDay);

            var affected = await cmd.ExecuteNonQueryAsync();
            return affected > 0;
        }

        public async Task<PagedResult<PricingRule>> GetPricingRulesPagedAsync(int page, int pageSize, int? categoryId, string? ruleType)
        {
            var safePage = page < 1 ? 1 : page;
            var safeSize = pageSize < 1 ? 10 : (pageSize > 100 ? 100 : pageSize);
            var offset = (safePage - 1) * safeSize;
            var cleanType = string.IsNullOrWhiteSpace(ruleType) ? null : ruleType.Trim();

            const string countSql = @"
                SELECT COUNT(pr.c_pricingruleid)
                FROM t_pricingrule AS pr
                WHERE (@categoryId IS NULL OR pr.c_categoryid = @categoryId)
                  AND (@ruleType IS NULL OR pr.c_ruletype = @ruleType);";

            const string dataSql = @"
                SELECT
                    pr.c_pricingruleid,
                    pr.c_categoryid,
                    pr.c_rulename,
                    pr.c_ruletype,
                    pr.c_multiplier,
                    pr.c_startdate,
                    pr.c_enddate,
                    pr.c_mindurationdays,
                    pr.c_priority,
                    pr.c_isactive,
                    pr.c_createdat,
                    COALESCE(c.c_categoryname, 'All Categories') AS c_categoryname
                FROM t_pricingrule AS pr
                LEFT JOIN t_category AS c
                    ON pr.c_categoryid = c.c_categoryid
                WHERE (@categoryId IS NULL OR pr.c_categoryid = @categoryId)
                  AND (@ruleType IS NULL OR pr.c_ruletype = @ruleType)
                ORDER BY pr.c_priority ASC, pr.c_pricingruleid DESC
                LIMIT @limit OFFSET @offset;";

            var items = new List<PricingRule>();
            var total = 0;

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();

            await using (var countCmd = new NpgsqlCommand(countSql, conn))
            {
                countCmd.Parameters.Add(new NpgsqlParameter("@categoryId", NpgsqlDbType.Integer) { Value = (object?)categoryId ?? DBNull.Value });
                countCmd.Parameters.Add(new NpgsqlParameter("@ruleType", NpgsqlDbType.Varchar) { Value = (object?)cleanType ?? DBNull.Value });
                var scalar = await countCmd.ExecuteScalarAsync();
                total = Convert.ToInt32(scalar);
            }

            await using (var dataCmd = new NpgsqlCommand(dataSql, conn))
            {
                dataCmd.Parameters.Add(new NpgsqlParameter("@categoryId", NpgsqlDbType.Integer) { Value = (object?)categoryId ?? DBNull.Value });
                dataCmd.Parameters.Add(new NpgsqlParameter("@ruleType", NpgsqlDbType.Varchar) { Value = (object?)cleanType ?? DBNull.Value });
                dataCmd.Parameters.AddWithValue("@limit", safeSize);
                dataCmd.Parameters.AddWithValue("@offset", offset);

                await using var reader = await dataCmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    items.Add(new PricingRule
                    {
                        CPricingRuleId = reader.GetInt32(0),
                        CCategoryId = reader.IsDBNull(1) ? null : reader.GetInt32(1),
                        CRuleName = reader.GetString(2),
                        CRuleType = reader.GetString(3),
                        CMultiplier = reader.GetDecimal(4),
                        CStartDate = reader.IsDBNull(5) ? null : reader.GetFieldValue<DateTime>(5),
                        CEndDate = reader.IsDBNull(6) ? null : reader.GetFieldValue<DateTime>(6),
                        CMinDurationDays = reader.IsDBNull(7) ? null : reader.GetInt32(7),
                        CPriority = reader.GetInt32(8),
                        CIsActive = reader.GetBoolean(9),
                        CCreatedAt = reader.GetFieldValue<DateTime>(10),
                        CategoryName = reader.GetString(11)
                    });
                }
            }

            return new PagedResult<PricingRule>(items, total, safePage, safeSize);
        }

        public async Task<int> CreatePricingRuleAsync(PricingRule rule)
        {
            const string sql = @"
                INSERT INTO t_pricingrule
                (
                    c_categoryid,
                    c_rulename,
                    c_ruletype,
                    c_multiplier,
                    c_startdate,
                    c_enddate,
                    c_mindurationdays,
                    c_priority,
                    c_isactive
                )
                VALUES
                (
                    @categoryId,
                    @ruleName,
                    @ruleType,
                    @multiplier,
                    @startDate,
                    @endDate,
                    @minDurationDays,
                    @priority,
                    @isActive
                )
                RETURNING c_pricingruleid;";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);

            cmd.Parameters.Add(new NpgsqlParameter("@categoryId", NpgsqlDbType.Integer) { Value = rule.CCategoryId.HasValue && rule.CCategoryId.Value > 0 ? rule.CCategoryId.Value : DBNull.Value });
            cmd.Parameters.AddWithValue("@ruleName", rule.CRuleName.Trim());
            cmd.Parameters.AddWithValue("@ruleType", rule.CRuleType.Trim());
            cmd.Parameters.AddWithValue("@multiplier", Math.Clamp(rule.CMultiplier, 0.50m, 2.50m));
            cmd.Parameters.Add(new NpgsqlParameter("@startDate", NpgsqlDbType.Date) { Value = rule.CStartDate.HasValue ? rule.CStartDate.Value.Date : DBNull.Value });
            cmd.Parameters.Add(new NpgsqlParameter("@endDate", NpgsqlDbType.Date) { Value = rule.CEndDate.HasValue ? rule.CEndDate.Value.Date : DBNull.Value });
            cmd.Parameters.Add(new NpgsqlParameter("@minDurationDays", NpgsqlDbType.Integer) { Value = rule.CMinDurationDays.HasValue && rule.CMinDurationDays.Value > 0 ? rule.CMinDurationDays.Value : DBNull.Value });
            cmd.Parameters.AddWithValue("@priority", rule.CPriority < 1 ? 1 : rule.CPriority);
            cmd.Parameters.AddWithValue("@isActive", rule.CIsActive);

            var scalar = await cmd.ExecuteScalarAsync();
            return Convert.ToInt32(scalar);
        }

        public async Task<bool> UpdatePricingRuleAsync(PricingRule rule)
        {
            const string sql = @"
                UPDATE t_pricingrule
                SET
                    c_categoryid = @categoryId,
                    c_rulename = @ruleName,
                    c_ruletype = @ruleType,
                    c_multiplier = @multiplier,
                    c_startdate = @startDate,
                    c_enddate = @endDate,
                    c_mindurationdays = @minDurationDays,
                    c_priority = @priority,
                    c_isactive = @isActive
                WHERE (c_pricingruleid = @pricingRuleId);";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);

            cmd.Parameters.AddWithValue("@pricingRuleId", rule.CPricingRuleId);
            cmd.Parameters.Add(new NpgsqlParameter("@categoryId", NpgsqlDbType.Integer) { Value = rule.CCategoryId.HasValue && rule.CCategoryId.Value > 0 ? rule.CCategoryId.Value : DBNull.Value });
            cmd.Parameters.AddWithValue("@ruleName", rule.CRuleName.Trim());
            cmd.Parameters.AddWithValue("@ruleType", rule.CRuleType.Trim());
            cmd.Parameters.AddWithValue("@multiplier", Math.Clamp(rule.CMultiplier, 0.50m, 2.50m));
            cmd.Parameters.Add(new NpgsqlParameter("@startDate", NpgsqlDbType.Date) { Value = rule.CStartDate.HasValue ? rule.CStartDate.Value.Date : DBNull.Value });
            cmd.Parameters.Add(new NpgsqlParameter("@endDate", NpgsqlDbType.Date) { Value = rule.CEndDate.HasValue ? rule.CEndDate.Value.Date : DBNull.Value });
            cmd.Parameters.Add(new NpgsqlParameter("@minDurationDays", NpgsqlDbType.Integer) { Value = rule.CMinDurationDays.HasValue && rule.CMinDurationDays.Value > 0 ? rule.CMinDurationDays.Value : DBNull.Value });
            cmd.Parameters.AddWithValue("@priority", rule.CPriority < 1 ? 1 : rule.CPriority);
            cmd.Parameters.AddWithValue("@isActive", rule.CIsActive);

            var affected = await cmd.ExecuteNonQueryAsync();
            return affected > 0;
        }

        public async Task<PagedResult<Promotion>> GetPromotionsPagedAsync(int page, int pageSize, bool? activeOnly)
        {
            var safePage = page < 1 ? 1 : page;
            var safeSize = pageSize < 1 ? 10 : (pageSize > 100 ? 100 : pageSize);
            var offset = (safePage - 1) * safeSize;

            const string countSql = @"
                SELECT COUNT(pm.c_promotionid)
                FROM t_promotion AS pm
                WHERE (@activeOnly IS NULL OR pm.c_isactive = @activeOnly);";

            const string dataSql = @"
                SELECT
                    pm.c_promotionid,
                    pm.c_promocode,
                    pm.c_description,
                    pm.c_discountpercent,
                    pm.c_maxdiscountamount,
                    pm.c_minbookingamount,
                    pm.c_validfrom,
                    pm.c_validto,
                    pm.c_usagelimit,
                    pm.c_usedcount,
                    pm.c_isactive
                FROM t_promotion AS pm
                WHERE (@activeOnly IS NULL OR pm.c_isactive = @activeOnly)
                ORDER BY pm.c_promotionid DESC
                LIMIT @limit OFFSET @offset;";

            var items = new List<Promotion>();
            var total = 0;

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();

            await using (var countCmd = new NpgsqlCommand(countSql, conn))
            {
                countCmd.Parameters.Add(new NpgsqlParameter("@activeOnly", NpgsqlDbType.Boolean) { Value = (object?)activeOnly ?? DBNull.Value });
                var scalar = await countCmd.ExecuteScalarAsync();
                total = Convert.ToInt32(scalar);
            }

            await using (var dataCmd = new NpgsqlCommand(dataSql, conn))
            {
                dataCmd.Parameters.Add(new NpgsqlParameter("@activeOnly", NpgsqlDbType.Boolean) { Value = (object?)activeOnly ?? DBNull.Value });
                dataCmd.Parameters.AddWithValue("@limit", safeSize);
                dataCmd.Parameters.AddWithValue("@offset", offset);

                await using var reader = await dataCmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    items.Add(MapPromotion(reader));
                }
            }

            return new PagedResult<Promotion>(items, total, safePage, safeSize);
        }

        public async Task<Promotion?> GetPromotionByCodeAsync(string promoCode)
        {
            const string sql = @"
                SELECT
                    pm.c_promotionid,
                    pm.c_promocode,
                    pm.c_description,
                    pm.c_discountpercent,
                    pm.c_maxdiscountamount,
                    pm.c_minbookingamount,
                    pm.c_validfrom,
                    pm.c_validto,
                    pm.c_usagelimit,
                    pm.c_usedcount,
                    pm.c_isactive
                FROM t_promotion AS pm
                WHERE (UPPER(pm.c_promocode) = UPPER(@promoCode))
                LIMIT 1;";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@promoCode", promoCode.Trim());

            await using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return MapPromotion(reader);
            }

            return null;
        }

        public async Task<int> CreatePromotionAsync(Promotion promotion)
        {
            const string sql = @"
                INSERT INTO t_promotion
                (
                    c_promocode,
                    c_description,
                    c_discountpercent,
                    c_maxdiscountamount,
                    c_minbookingamount,
                    c_validfrom,
                    c_validto,
                    c_usagelimit,
                    c_usedcount,
                    c_isactive
                )
                VALUES
                (
                    @promoCode,
                    @description,
                    @discountPercent,
                    @maxDiscountAmount,
                    @minBookingAmount,
                    @validFrom,
                    @validTo,
                    @usageLimit,
                    0,
                    @isActive
                )
                RETURNING c_promotionid;";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@promoCode", promotion.CPromoCode.Trim().ToUpperInvariant());
            cmd.Parameters.AddWithValue("@description", promotion.CDescription.Trim());
            cmd.Parameters.AddWithValue("@discountPercent", promotion.CDiscountPercent);
            cmd.Parameters.AddWithValue("@maxDiscountAmount", promotion.CMaxDiscountAmount);
            cmd.Parameters.AddWithValue("@minBookingAmount", promotion.CMinBookingAmount);
            cmd.Parameters.Add(new NpgsqlParameter("@validFrom", NpgsqlDbType.TimestampTz) { Value = promotion.CValidFrom.ToUniversalTime() });
            cmd.Parameters.Add(new NpgsqlParameter("@validTo", NpgsqlDbType.TimestampTz) { Value = promotion.CValidTo.ToUniversalTime() });
            cmd.Parameters.AddWithValue("@usageLimit", promotion.CUsageLimit);
            cmd.Parameters.AddWithValue("@isActive", promotion.CIsActive);

            var scalar = await cmd.ExecuteScalarAsync();
            return Convert.ToInt32(scalar);
        }

        public async Task<bool> UpdatePromotionAsync(Promotion promotion)
        {
            const string sql = @"
                UPDATE t_promotion
                SET
                    c_promocode = @promoCode,
                    c_description = @description,
                    c_discountpercent = @discountPercent,
                    c_maxdiscountamount = @maxDiscountAmount,
                    c_minbookingamount = @minBookingAmount,
                    c_validfrom = @validFrom,
                    c_validto = @validTo,
                    c_usagelimit = @usageLimit,
                    c_isactive = @isActive
                WHERE (c_promotionid = @promotionId);";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@promotionId", promotion.CPromotionId);
            cmd.Parameters.AddWithValue("@promoCode", promotion.CPromoCode.Trim().ToUpperInvariant());
            cmd.Parameters.AddWithValue("@description", promotion.CDescription.Trim());
            cmd.Parameters.AddWithValue("@discountPercent", promotion.CDiscountPercent);
            cmd.Parameters.AddWithValue("@maxDiscountAmount", promotion.CMaxDiscountAmount);
            cmd.Parameters.AddWithValue("@minBookingAmount", promotion.CMinBookingAmount);
            cmd.Parameters.Add(new NpgsqlParameter("@validFrom", NpgsqlDbType.TimestampTz) { Value = promotion.CValidFrom.ToUniversalTime() });
            cmd.Parameters.Add(new NpgsqlParameter("@validTo", NpgsqlDbType.TimestampTz) { Value = promotion.CValidTo.ToUniversalTime() });
            cmd.Parameters.AddWithValue("@usageLimit", promotion.CUsageLimit);
            cmd.Parameters.AddWithValue("@isActive", promotion.CIsActive);

            var affected = await cmd.ExecuteNonQueryAsync();
            return affected > 0;
        }

        private static RateCard MapRateCard(NpgsqlDataReader reader)
        {
            return new RateCard
            {
                CRateCardId = reader.GetInt32(0),
                CCategoryId = reader.GetInt32(1),
                CHourlyRate = reader.GetDecimal(2),
                CDailyRate = reader.GetDecimal(3),
                CWeeklyRate = reader.GetDecimal(4),
                CExtraKmRate = reader.GetDecimal(5),
                CIncludedKmPerDay = reader.GetInt32(6),
                CUpdatedAt = reader.GetFieldValue<DateTime>(7),
                CategoryName = reader.GetString(8)
            };
        }

        private static Promotion MapPromotion(NpgsqlDataReader reader)
        {
            return new Promotion
            {
                CPromotionId = reader.GetInt32(0),
                CPromoCode = reader.GetString(1),
                CDescription = reader.GetString(2),
                CDiscountPercent = reader.GetDecimal(3),
                CMaxDiscountAmount = reader.GetDecimal(4),
                CMinBookingAmount = reader.GetDecimal(5),
                CValidFrom = reader.GetFieldValue<DateTime>(6),
                CValidTo = reader.GetFieldValue<DateTime>(7),
                CUsageLimit = reader.GetInt32(8),
                CUsedCount = reader.GetInt32(9),
                CIsActive = reader.GetBoolean(10)
            };
        }

        #endregion
    }
}
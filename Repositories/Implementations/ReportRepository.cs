using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Npgsql;
using NpgsqlTypes;
using Repositories.Interfaces;

namespace Repositories.Implementations
{
    public class ReportRepository : IReportRepository
    {
        #region Variable Declaration

        private readonly string _connectionString;

        #endregion

        #region Common

        public ReportRepository(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") ?? string.Empty;
        }

        #endregion

        #region Functions

        public async Task<Dictionary<string, object?>> GetKpiCountsAsync()
        {
            const string sql = @"
                SELECT
                    (SELECT COUNT(v.c_vehicleid)::INTEGER FROM t_vehicle AS v WHERE (v.c_isactive = TRUE)) AS c_totalvehicles,
                    (SELECT COUNT(v.c_vehicleid)::INTEGER FROM t_vehicle AS v WHERE (v.c_isactive = TRUE AND v.c_status = 'Available')) AS c_availablevehicles,
                    (SELECT COUNT(v.c_vehicleid)::INTEGER FROM t_vehicle AS v WHERE (v.c_isactive = TRUE AND v.c_status = 'Rented')) AS c_rentedvehicles,
                    (SELECT COUNT(v.c_vehicleid)::INTEGER FROM t_vehicle AS v WHERE (v.c_isactive = TRUE AND v.c_status = 'Maintenance')) AS c_maintenancevehicles,
                    (SELECT COUNT(b.c_bookingid)::INTEGER FROM t_booking AS b WHERE (b.c_status IN ('Confirmed', 'Active', 'Completed'))) AS c_totalbookings,
                    (SELECT COUNT(b.c_bookingid)::INTEGER FROM t_booking AS b WHERE (b.c_status IN ('Confirmed', 'Active'))) AS c_activebookings,
                    (SELECT COALESCE(SUM(b.c_totalamount - b.c_depositamount), 0.00)::NUMERIC(14,2) FROM t_booking AS b WHERE (b.c_status IN ('Confirmed', 'Active', 'Completed'))) AS c_totalrevenue,
                    (SELECT COALESCE(SUM(mj.c_actualcost), 0.00)::NUMERIC(14,2) FROM t_maintenancejob AS mj WHERE (mj.c_status = 'Completed')) AS c_totaloperatingcost,
                    (SELECT COUNT(vw.c_vehicleid)::INTEGER FROM vw_maintenancedue AS vw) AS c_maintenanceduecount,
                    (SELECT COALESCE(AVG(rv.c_rating), 5.00)::NUMERIC(4,2) FROM t_review AS rv) AS c_avgcustomerrating,
                    (SELECT COALESCE(AVG(dh.c_utilizationpercent), 0.00)::NUMERIC(5,2) FROM t_demandhistory AS dh WHERE (dh.c_demanddate >= (SELECT MAX(c_demanddate) - INTERVAL '30 days' FROM t_demandhistory))) AS c_avgutilization30d;";

            var kpis = new Dictionary<string, object?>();
            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            await using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                kpis["totalVehicles"] = reader.GetInt32(0);
                kpis["availableVehicles"] = reader.GetInt32(1);
                kpis["rentedVehicles"] = reader.GetInt32(2);
                kpis["maintenanceVehicles"] = reader.GetInt32(3);
                kpis["totalBookings"] = reader.GetInt32(4);
                kpis["activeBookings"] = reader.GetInt32(5);
                kpis["totalRevenue"] = reader.GetDecimal(6);
                kpis["totalOperatingCost"] = reader.GetDecimal(7);
                kpis["maintenanceDueCount"] = reader.GetInt32(8);
                kpis["avgCustomerRating"] = reader.GetDecimal(9);
                kpis["fleetUtilizationPercent"] = reader.GetDecimal(10);
            }

            return kpis;
        }

        public async Task<List<Dictionary<string, object?>>> GetMonthlyRevenueTrendAsync(int months = 12)
        {
            var safeMonths = months < 3 ? 6 : (months > 24 ? 24 : months);

            const string sql = @"
                WITH cte_rev AS
                (
                    SELECT
                        TO_CHAR(DATE_TRUNC('month', b.c_pickuptimestamp), 'YYYY-MM') AS c_monthkey,
                        COUNT(b.c_bookingid)::INTEGER AS c_bookingcount,
                        COALESCE(SUM(b.c_totalamount - b.c_depositamount), 0.00)::NUMERIC(14,2) AS c_netrevenue,
                        COALESCE(SUM(b.c_gstamount), 0.00)::NUMERIC(14,2) AS c_gstcollected
                    FROM t_booking AS b
                    WHERE (b.c_status IN ('Confirmed', 'Active', 'Completed'))
                    GROUP BY TO_CHAR(DATE_TRUNC('month', b.c_pickuptimestamp), 'YYYY-MM')
                ),
                cte_cost AS
                (
                    SELECT
                        TO_CHAR(DATE_TRUNC('month', COALESCE(mj.c_completeddate, mj.c_scheduleddate)), 'YYYY-MM') AS c_monthkey,
                        COALESCE(SUM(mj.c_actualcost), 0.00)::NUMERIC(14,2) AS c_maintcost
                    FROM t_maintenancejob AS mj
                    WHERE (mj.c_status = 'Completed')
                    GROUP BY TO_CHAR(DATE_TRUNC('month', COALESCE(mj.c_completeddate, mj.c_scheduleddate)), 'YYYY-MM')
                )
                SELECT
                    r.c_monthkey,
                    r.c_bookingcount,
                    r.c_netrevenue,
                    r.c_gstcollected,
                    COALESCE(c.c_maintcost, 0.00)::NUMERIC(14,2) AS c_operatingcost
                FROM cte_rev AS r
                LEFT JOIN cte_cost AS c
                    ON r.c_monthkey = c.c_monthkey
                ORDER BY r.c_monthkey DESC
                LIMIT @monthsLimit;";

            var list = new List<Dictionary<string, object?>>();
            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@monthsLimit", safeMonths);

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(new Dictionary<string, object?>
                {
                    ["month"] = reader.GetString(0),
                    ["bookingCount"] = reader.GetInt32(1),
                    ["netRevenue"] = reader.GetDecimal(2),
                    ["gstCollected"] = reader.GetDecimal(3),
                    ["operatingCost"] = reader.GetDecimal(4)
                });
            }

            list.Reverse();
            return list;
        }

        public async Task<List<Dictionary<string, object?>>> GetCategoryUtilizationBreakdownAsync()
        {
            const string sql = @"
                WITH cte_cat AS
                (
                    SELECT
                        c.c_categoryid,
                        c.c_categoryname,
                        COUNT(DISTINCT v.c_vehicleid)::INTEGER AS c_fleetcount,
                        COUNT(b.c_bookingid)::INTEGER AS c_bookingcount,
                        COALESCE(SUM(b.c_totalamount - b.c_depositamount), 0.00)::NUMERIC(14,2) AS c_netrevenue,
                        COALESCE((SELECT AVG(dh.c_utilizationpercent) FROM t_demandhistory AS dh WHERE dh.c_categoryid = c.c_categoryid), 0.00)::NUMERIC(5,2) AS c_avgutilization
                    FROM t_category AS c
                    LEFT JOIN t_vehicle AS v
                        ON c.c_categoryid = v.c_categoryid
                        AND v.c_isactive = TRUE
                    LEFT JOIN t_booking AS b
                        ON v.c_vehicleid = b.c_vehicleid
                        AND b.c_status IN ('Confirmed', 'Active', 'Completed')
                    WHERE (c.c_isactive = TRUE)
                    GROUP BY c.c_categoryid, c.c_categoryname
                )
                SELECT
                    ct.c_categoryid,
                    ct.c_categoryname,
                    ct.c_fleetcount,
                    ct.c_bookingcount,
                    ct.c_netrevenue,
                    ct.c_avgutilization,
                    RANK() OVER (ORDER BY ct.c_netrevenue DESC)::INTEGER AS c_revenuerank
                FROM cte_cat AS ct
                ORDER BY c_revenuerank ASC;";

            var list = new List<Dictionary<string, object?>>();
            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(new Dictionary<string, object?>
                {
                    ["categoryId"] = reader.GetInt32(0),
                    ["categoryName"] = reader.GetString(1),
                    ["fleetCount"] = reader.GetInt32(2),
                    ["bookingCount"] = reader.GetInt32(3),
                    ["netRevenue"] = reader.GetDecimal(4),
                    ["avgUtilizationPercent"] = reader.GetDecimal(5),
                    ["revenueRank"] = reader.GetInt32(6)
                });
            }

            return list;
        }

        public async Task<List<Dictionary<string, object?>>> GetRevenueRollupReportAsync(
            DateTime startDate,
            DateTime endDate)
        {
            const string sql = @"
                SELECT
                    CASE
                        WHEN (GROUPING(c.c_categoryname) = 1) THEN 'Grand Total (All Categories)'
                        ELSE c.c_categoryname
                    END AS c_categorylabel,
                    CASE
                        WHEN (GROUPING(c.c_categoryname) = 1 AND GROUPING(TO_CHAR(DATE_TRUNC('month', b.c_pickuptimestamp), 'YYYY-MM')) = 1) THEN 'All Months'
                        WHEN (GROUPING(TO_CHAR(DATE_TRUNC('month', b.c_pickuptimestamp), 'YYYY-MM')) = 1) THEN 'Category Subtotal'
                        ELSE TO_CHAR(DATE_TRUNC('month', b.c_pickuptimestamp), 'YYYY-MM')
                    END AS c_monthlabel,
                    COUNT(b.c_bookingid)::INTEGER AS c_bookingcount,
                    COALESCE(SUM(b.c_baserate + b.c_extrasamount), 0.00)::NUMERIC(14,2) AS c_grossrental,
                    COALESCE(SUM(b.c_discountamount), 0.00)::NUMERIC(14,2) AS c_totaldiscounts,
                    COALESCE(SUM(b.c_gstamount), 0.00)::NUMERIC(14,2) AS c_totalgst,
                    COALESCE(SUM(b.c_totalamount - b.c_depositamount), 0.00)::NUMERIC(14,2) AS c_netrevenue,
                    (GROUPING(c.c_categoryname) + GROUPING(TO_CHAR(DATE_TRUNC('month', b.c_pickuptimestamp), 'YYYY-MM')) > 0) AS c_issubtotal
                FROM t_booking AS b
                INNER JOIN t_vehicle AS v
                    ON b.c_vehicleid = v.c_vehicleid
                INNER JOIN t_category AS c
                    ON v.c_categoryid = c.c_categoryid
                WHERE (b.c_status IN ('Confirmed', 'Active', 'Completed'))
                  AND (b.c_pickuptimestamp >= @startUtc)
                  AND (b.c_pickuptimestamp <= @endUtc)
                GROUP BY ROLLUP
                (
                    c.c_categoryname,
                    TO_CHAR(DATE_TRUNC('month', b.c_pickuptimestamp), 'YYYY-MM')
                )
                ORDER BY
                    GROUPING(c.c_categoryname) ASC,
                    c.c_categoryname ASC NULLS LAST,
                    GROUPING(TO_CHAR(DATE_TRUNC('month', b.c_pickuptimestamp), 'YYYY-MM')) ASC,
                    c_monthlabel DESC;";

            var list = new List<Dictionary<string, object?>>();
            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);

            var startUtc = startDate.Kind == DateTimeKind.Utc ? startDate : DateTime.SpecifyKind(startDate.Date, DateTimeKind.Utc);
            var endUtc = endDate.Kind == DateTimeKind.Utc ? endDate : DateTime.SpecifyKind(endDate.Date.AddDays(1).AddSeconds(-1), DateTimeKind.Utc);

            cmd.Parameters.Add(new NpgsqlParameter("@startUtc", NpgsqlDbType.TimestampTz) { Value = startUtc });
            cmd.Parameters.Add(new NpgsqlParameter("@endUtc", NpgsqlDbType.TimestampTz) { Value = endUtc });

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(new Dictionary<string, object?>
                {
                    ["categoryName"] = reader.GetString(0),
                    ["revenueMonth"] = reader.GetString(1),
                    ["bookingCount"] = reader.GetInt32(2),
                    ["grossRental"] = reader.GetDecimal(3),
                    ["totalDiscounts"] = reader.GetDecimal(4),
                    ["totalGst"] = reader.GetDecimal(5),
                    ["netRevenue"] = reader.GetDecimal(6),
                    ["isSubtotal"] = reader.GetBoolean(7)
                });
            }

            return list;
        }

        public async Task<List<Dictionary<string, object?>>> GetUtilizationCubeReportAsync()
        {
            const string sql = @"
                SELECT
                    CASE WHEN (GROUPING(l.c_city) = 1) THEN 'All Gujarat Cities' ELSE l.c_city END AS c_citylabel,
                    CASE WHEN (GROUPING(c.c_categoryname) = 1) THEN 'All Categories' ELSE c.c_categoryname END AS c_categorylabel,
                    COUNT(DISTINCT v.c_vehicleid)::INTEGER AS c_vehiclecount,
                    COUNT(b.c_bookingid)::INTEGER AS c_bookingcount,
                    COALESCE(SUM(EXTRACT(EPOCH FROM (b.c_returntimestamp - b.c_pickuptimestamp)) / 3600.0), 0.00)::NUMERIC(12,2) AS c_rentedhours,
                    COALESCE(SUM(b.c_totalamount - b.c_depositamount), 0.00)::NUMERIC(14,2) AS c_netrevenue,
                    (GROUPING(l.c_city) + GROUPING(c.c_categoryname) > 0) AS c_issubtotal
                FROM t_vehicle AS v
                INNER JOIN t_category AS c
                    ON v.c_categoryid = c.c_categoryid
                INNER JOIN t_location AS l
                    ON v.c_locationid = l.c_locationid
                LEFT JOIN t_booking AS b
                    ON v.c_vehicleid = b.c_vehicleid
                    AND b.c_status IN ('Confirmed', 'Active', 'Completed')
                WHERE (v.c_isactive = TRUE)
                GROUP BY CUBE (l.c_city, c.c_categoryname)
                ORDER BY
                    GROUPING(l.c_city) ASC,
                    l.c_city ASC NULLS LAST,
                    GROUPING(c.c_categoryname) ASC,
                    c.c_categoryname ASC NULLS LAST;";

            var list = new List<Dictionary<string, object?>>();
            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(new Dictionary<string, object?>
                {
                    ["city"] = reader.GetString(0),
                    ["categoryName"] = reader.GetString(1),
                    ["vehicleCount"] = reader.GetInt32(2),
                    ["bookingCount"] = reader.GetInt32(3),
                    ["rentedHours"] = reader.GetDecimal(4),
                    ["netRevenue"] = reader.GetDecimal(5),
                    ["isSubtotal"] = reader.GetBoolean(6)
                });
            }

            return list;
        }

        public async Task<List<Dictionary<string, object?>>> GetOperatingCostGroupingSetsReportAsync(
            DateTime startDate,
            DateTime endDate)
        {
            const string sql = @"
                SELECT
                    CASE WHEN (GROUPING(c.c_categoryname) = 1) THEN 'All Fleet Categories' ELSE c.c_categoryname END AS c_categorylabel,
                    CASE WHEN (GROUPING(mj.c_jobtype) = 1) THEN 'All Job Types' ELSE mj.c_jobtype END AS c_jobtypelabel,
                    COUNT(mj.c_maintenancejobid)::INTEGER AS c_jobcount,
                    COALESCE(SUM(mj.c_actualcost), 0.00)::NUMERIC(14,2) AS c_totalcost,
                    COALESCE(AVG(mj.c_actualcost), 0.00)::NUMERIC(12,2) AS c_avgjobcost,
                    (GROUPING(c.c_categoryname) + GROUPING(mj.c_jobtype) > 0) AS c_issubtotal
                FROM t_maintenancejob AS mj
                INNER JOIN t_vehicle AS v
                    ON mj.c_vehicleid = v.c_vehicleid
                INNER JOIN t_category AS c
                    ON v.c_categoryid = c.c_categoryid
                WHERE (mj.c_scheduleddate >= @startDate)
                  AND (mj.c_scheduleddate <= @endDate)
                GROUP BY GROUPING SETS
                (
                    (c.c_categoryname, mj.c_jobtype),
                    (c.c_categoryname),
                    ()
                )
                ORDER BY
                    GROUPING(c.c_categoryname) ASC,
                    c.c_categoryname ASC NULLS LAST,
                    GROUPING(mj.c_jobtype) ASC,
                    mj.c_jobtype ASC NULLS LAST;";

            var list = new List<Dictionary<string, object?>>();
            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.Add(new NpgsqlParameter("@startDate", NpgsqlDbType.Date) { Value = startDate.Date });
            cmd.Parameters.Add(new NpgsqlParameter("@endDate", NpgsqlDbType.Date) { Value = endDate.Date });

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(new Dictionary<string, object?>
                {
                    ["categoryName"] = reader.GetString(0),
                    ["jobType"] = reader.GetString(1),
                    ["jobCount"] = reader.GetInt32(2),
                    ["totalCost"] = reader.GetDecimal(3),
                    ["avgJobCost"] = reader.GetDecimal(4),
                    ["isSubtotal"] = reader.GetBoolean(5)
                });
            }

            return list;
        }

        #endregion
    }
}
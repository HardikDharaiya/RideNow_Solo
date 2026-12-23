using System;
using System.Collections.Generic;
using System.Data;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Npgsql;
using NpgsqlTypes;
using Repositories.Interfaces;
using Repositories.Models;

namespace Repositories.Implementations
{
    public class MaintenanceRepository : IMaintenanceRepository
    {
        #region Variable Declaration

        private readonly string _connectionString;

        #endregion

        #region Common

        public MaintenanceRepository(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") ?? string.Empty;
        }

        #endregion

        #region Functions

        public async Task<List<MaintenancePlan>> GetAllPlansAsync()
        {
            const string sql = @"
                SELECT
                    mp.c_maintenanceplanid,
                    mp.c_categoryid,
                    mp.c_planname,
                    mp.c_intervalkm,
                    mp.c_intervaldays,
                    mp.c_estimatedcost,
                    mp.c_checklistjson::TEXT,
                    mp.c_isactive,
                    c.c_categoryname
                FROM t_maintenanceplan AS mp
                INNER JOIN t_category AS c
                    ON mp.c_categoryid = c.c_categoryid
                ORDER BY mp.c_categoryid ASC, mp.c_maintenanceplanid ASC;";

            var list = new List<MaintenancePlan>();
            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(new MaintenancePlan
                {
                    CMaintenancePlanId = reader.GetInt32(0),
                    CCategoryId = reader.GetInt32(1),
                    CPlanName = reader.GetString(2),
                    CIntervalKm = reader.GetInt32(3),
                    CIntervalDays = reader.GetInt32(4),
                    CEstimatedCost = reader.GetDecimal(5),
                    CChecklistJson = reader.GetString(6),
                    CIsActive = reader.GetBoolean(7),
                    CategoryName = reader.GetString(8)
                });
            }

            return list;
        }

        public async Task<int> CreatePlanAsync(MaintenancePlan plan)
        {
            const string sql = @"
                INSERT INTO t_maintenanceplan
                (
                    c_categoryid,
                    c_planname,
                    c_intervalkm,
                    c_intervaldays,
                    c_estimatedcost,
                    c_checklistjson,
                    c_isactive
                )
                VALUES
                (
                    @categoryId,
                    @planName,
                    @intervalKm,
                    @intervalDays,
                    @estimatedCost,
                    @checklistJson,
                    @isActive
                )
                RETURNING c_maintenanceplanid;";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@categoryId", plan.CCategoryId);
            cmd.Parameters.AddWithValue("@planName", plan.CPlanName.Trim());
            cmd.Parameters.AddWithValue("@intervalKm", plan.CIntervalKm);
            cmd.Parameters.AddWithValue("@intervalDays", plan.CIntervalDays);
            cmd.Parameters.AddWithValue("@estimatedCost", plan.CEstimatedCost);
            cmd.Parameters.Add(new NpgsqlParameter("@checklistJson", NpgsqlDbType.Jsonb)
            {
                Value = string.IsNullOrWhiteSpace(plan.CChecklistJson) ? "[]" : plan.CChecklistJson
            });
            cmd.Parameters.AddWithValue("@isActive", plan.CIsActive);

            var scalar = await cmd.ExecuteScalarAsync();
            return Convert.ToInt32(scalar);
        }

        public async Task<bool> UpdatePlanAsync(MaintenancePlan plan)
        {
            const string sql = @"
                UPDATE t_maintenanceplan
                SET
                    c_categoryid = @categoryId,
                    c_planname = @planName,
                    c_intervalkm = @intervalKm,
                    c_intervaldays = @intervalDays,
                    c_estimatedcost = @estimatedCost,
                    c_checklistjson = @checklistJson,
                    c_isactive = @isActive
                WHERE (c_maintenanceplanid = @planId);";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@planId", plan.CMaintenancePlanId);
            cmd.Parameters.AddWithValue("@categoryId", plan.CCategoryId);
            cmd.Parameters.AddWithValue("@planName", plan.CPlanName.Trim());
            cmd.Parameters.AddWithValue("@intervalKm", plan.CIntervalKm);
            cmd.Parameters.AddWithValue("@intervalDays", plan.CIntervalDays);
            cmd.Parameters.AddWithValue("@estimatedCost", plan.CEstimatedCost);
            cmd.Parameters.Add(new NpgsqlParameter("@checklistJson", NpgsqlDbType.Jsonb)
            {
                Value = string.IsNullOrWhiteSpace(plan.CChecklistJson) ? "[]" : plan.CChecklistJson
            });
            cmd.Parameters.AddWithValue("@isActive", plan.CIsActive);

            var affected = await cmd.ExecuteNonQueryAsync();
            return affected > 0;
        }

        public async Task<List<Dictionary<string, object?>>> GetMaintenanceDueListAsync()
        {
            const string sql = @"
                SELECT
                    vw.c_vehicleid,
                    vw.c_registrationnumber,
                    vw.c_brand,
                    vw.c_modelname,
                    vw.c_status,
                    vw.c_categoryid,
                    vw.c_categoryname,
                    vw.c_locationname,
                    vw.c_city,
                    vw.c_mileagekm,
                    vw.c_lastservicemileagekm,
                    vw.c_kmsincelastservice,
                    vw.c_maintenanceplanid,
                    vw.c_planname,
                    vw.c_intervalkm,
                    vw.c_lastservicedate,
                    vw.c_dayssincelastservice,
                    vw.c_intervaldays,
                    vw.c_estimatedcost,
                    vw.c_duereason
                FROM vw_maintenancedue AS vw
                ORDER BY vw.c_kmsincelastservice DESC, vw.c_vehicleid ASC;";

            var list = new List<Dictionary<string, object?>>();
            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var row = new Dictionary<string, object?>
                {
                    ["cVehicleId"] = reader.GetInt32(0),
                    ["cRegistrationNumber"] = reader.GetString(1),
                    ["cBrand"] = reader.GetString(2),
                    ["cModelName"] = reader.GetString(3),
                    ["cStatus"] = reader.GetString(4),
                    ["cCategoryId"] = reader.GetInt32(5),
                    ["cCategoryName"] = reader.GetString(6),
                    ["cLocationName"] = reader.GetString(7),
                    ["cCity"] = reader.GetString(8),
                    ["cMileageKm"] = reader.GetInt32(9),
                    ["cLastServiceMileageKm"] = reader.GetInt32(10),
                    ["cKmSinceLastService"] = reader.GetInt32(11),
                    ["cMaintenancePlanId"] = reader.GetInt32(12),
                    ["cPlanName"] = reader.GetString(13),
                    ["cIntervalKm"] = reader.GetInt32(14),
                    ["cLastServiceDate"] = reader.GetFieldValue<DateTime>(15),
                    ["cDaysSinceLastService"] = reader.GetInt32(16),
                    ["cIntervalDays"] = reader.GetInt32(17),
                    ["cEstimatedCost"] = reader.GetDecimal(18),
                    ["cDueReason"] = reader.GetString(19)
                };
                list.Add(row);
            }

            return list;
        }

        public async Task<PagedResult<MaintenanceJob>> GetJobsPagedAsync(
            int page,
            int pageSize,
            string? statusFilter,
            int? vehicleId)
        {
            var safePage = page < 1 ? 1 : page;
            var safeSize = pageSize < 1 ? 10 : (pageSize > 100 ? 100 : pageSize);
            var offset = (safePage - 1) * safeSize;
            var cleanStatus = string.IsNullOrWhiteSpace(statusFilter) ? null : statusFilter.Trim();

            const string countSql = @"
                SELECT COUNT(mj.c_maintenancejobid)
                FROM t_maintenancejob AS mj
                WHERE (@statusFilter IS NULL OR mj.c_status = @statusFilter)
                  AND (@vehicleId IS NULL OR mj.c_vehicleid = @vehicleId);";

            const string dataSql = @"
                SELECT
                    mj.c_maintenancejobid,
                    mj.c_vehicleid,
                    mj.c_maintenanceplanid,
                    mj.c_jobtype,
                    mj.c_description,
                    mj.c_scheduleddate,
                    mj.c_completeddate,
                    mj.c_odometeratservice,
                    mj.c_actualcost,
                    mj.c_workshopname,
                    mj.c_status,
                    mj.c_createdat,
                    v.c_registrationnumber,
                    v.c_brand,
                    v.c_modelname,
                    COALESCE(mp.c_planname, 'Custom Workshop Service') AS c_planname
                FROM t_maintenancejob AS mj
                INNER JOIN t_vehicle AS v
                    ON mj.c_vehicleid = v.c_vehicleid
                LEFT JOIN t_maintenanceplan AS mp
                    ON mj.c_maintenanceplanid = mp.c_maintenanceplanid
                WHERE (@statusFilter IS NULL OR mj.c_status = @statusFilter)
                  AND (@vehicleId IS NULL OR mj.c_vehicleid = @vehicleId)
                ORDER BY mj.c_scheduleddate DESC, mj.c_maintenancejobid DESC
                LIMIT @limit OFFSET @offset;";

            var items = new List<MaintenanceJob>();
            var total = 0;

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();

            await using (var countCmd = new NpgsqlCommand(countSql, conn))
            {
                countCmd.Parameters.Add(new NpgsqlParameter("@statusFilter", NpgsqlDbType.Varchar) { Value = (object?)cleanStatus ?? DBNull.Value });
                countCmd.Parameters.Add(new NpgsqlParameter("@vehicleId", NpgsqlDbType.Integer) { Value = (object?)vehicleId ?? DBNull.Value });
                var scalar = await countCmd.ExecuteScalarAsync();
                total = Convert.ToInt32(scalar);
            }

            await using (var dataCmd = new NpgsqlCommand(dataSql, conn))
            {
                dataCmd.Parameters.Add(new NpgsqlParameter("@statusFilter", NpgsqlDbType.Varchar) { Value = (object?)cleanStatus ?? DBNull.Value });
                dataCmd.Parameters.Add(new NpgsqlParameter("@vehicleId", NpgsqlDbType.Integer) { Value = (object?)vehicleId ?? DBNull.Value });
                dataCmd.Parameters.AddWithValue("@limit", safeSize);
                dataCmd.Parameters.AddWithValue("@offset", offset);

                await using var reader = await dataCmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    items.Add(new MaintenanceJob
                    {
                        CMaintenanceJobId = reader.GetInt32(0),
                        CVehicleId = reader.GetInt32(1),
                        CMaintenancePlanId = reader.IsDBNull(2) ? null : reader.GetInt32(2),
                        CJobType = reader.GetString(3),
                        CDescription = reader.GetString(4),
                        CScheduledDate = reader.GetFieldValue<DateTime>(5),
                        CCompletedDate = reader.IsDBNull(6) ? null : reader.GetFieldValue<DateTime>(6),
                        COdometerAtService = reader.GetInt32(7),
                        CActualCost = reader.GetDecimal(8),
                        CWorkshopName = reader.GetString(9),
                        CStatus = reader.GetString(10),
                        CCreatedAt = reader.GetFieldValue<DateTime>(11),
                        RegistrationNumber = reader.GetString(12),
                        VehicleBrand = reader.GetString(13),
                        VehicleModelName = reader.GetString(14),
                        PlanName = reader.GetString(15)
                    });
                }
            }

            return new PagedResult<MaintenanceJob>(items, total, safePage, safeSize);
        }

        public async Task<int> ScheduleJobAsync(MaintenanceJob job)
        {
            const string sql = @"
                CALL spr_maintenance_schedule(
                    @p_vehicleid,
                    @p_maintenanceplanid,
                    @p_jobtype,
                    @p_description,
                    @p_scheduleddate,
                    @p_workshopname,
                    @p_maintenancejobid
                );";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var tx = await conn.BeginTransactionAsync();

            try
            {
                await using var cmd = new NpgsqlCommand(sql, conn, tx);
                cmd.Parameters.AddWithValue("@p_vehicleid", job.CVehicleId);
                cmd.Parameters.Add(new NpgsqlParameter("@p_maintenanceplanid", NpgsqlDbType.Integer)
                {
                    Value = job.CMaintenancePlanId.HasValue && job.CMaintenancePlanId.Value > 0 ? job.CMaintenancePlanId.Value : DBNull.Value
                });
                cmd.Parameters.AddWithValue("@p_jobtype", string.IsNullOrWhiteSpace(job.CJobType) ? "Preventative" : job.CJobType.Trim());
                cmd.Parameters.AddWithValue("@p_description", job.CDescription.Trim());
                cmd.Parameters.Add(new NpgsqlParameter("@p_scheduleddate", NpgsqlDbType.Date) { Value = job.CScheduledDate.Date });
                cmd.Parameters.AddWithValue("@p_workshopname", job.CWorkshopName.Trim());

                var outJobId = new NpgsqlParameter("@p_maintenancejobid", NpgsqlDbType.Integer)
                {
                    Direction = ParameterDirection.InputOutput,
                    Value = DBNull.Value
                };
                cmd.Parameters.Add(outJobId);

                await cmd.ExecuteNonQueryAsync();
                await tx.CommitAsync();

                return Convert.ToInt32(outJobId.Value);
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public async Task<bool> CompleteJobAsync(
            int maintenanceJobId,
            decimal actualCost,
            int odometerAtService)
        {
            const string getJobSql = @"
                SELECT mj.c_vehicleid
                FROM t_maintenancejob AS mj
                WHERE (mj.c_maintenancejobid = @jobId)
                FOR UPDATE;";

            const string completeJobSql = @"
                UPDATE t_maintenancejob
                SET
                    c_status = 'Completed',
                    c_completeddate = CURRENT_DATE,
                    c_actualcost = @actualCost,
                    c_odometeratservice = GREATEST(c_odometeratservice, @odometer)
                WHERE (c_maintenancejobid = @jobId);";

            const string restoreVehicleSql = @"
                UPDATE t_vehicle
                SET
                    c_status = 'Available',
                    c_mileagekm = GREATEST(c_mileagekm, @odometer),
                    c_lastservicemileagekm = GREATEST(c_mileagekm, @odometer),
                    c_lastservicedate = CURRENT_DATE,
                    c_updatedat = CURRENT_TIMESTAMP
                WHERE (c_vehicleid = @vehicleId);";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var tx = await conn.BeginTransactionAsync();

            try
            {
                int vehicleId;
                await using (var getCmd = new NpgsqlCommand(getJobSql, conn, tx))
                {
                    getCmd.Parameters.AddWithValue("@jobId", maintenanceJobId);
                    var scalar = await getCmd.ExecuteScalarAsync();
                    if (scalar == null || scalar == DBNull.Value)
                    {
                        await tx.RollbackAsync();
                        return false;
                    }
                    vehicleId = Convert.ToInt32(scalar);
                }

                await using (var compCmd = new NpgsqlCommand(completeJobSql, conn, tx))
                {
                    compCmd.Parameters.AddWithValue("@jobId", maintenanceJobId);
                    compCmd.Parameters.AddWithValue("@actualCost", actualCost < 0m ? 0m : actualCost);
                    compCmd.Parameters.AddWithValue("@odometer", odometerAtService < 0 ? 0 : odometerAtService);
                    await compCmd.ExecuteNonQueryAsync();
                }

                await using (var vehCmd = new NpgsqlCommand(restoreVehicleSql, conn, tx))
                {
                    vehCmd.Parameters.AddWithValue("@vehicleId", vehicleId);
                    vehCmd.Parameters.AddWithValue("@odometer", odometerAtService < 0 ? 0 : odometerAtService);
                    await vehCmd.ExecuteNonQueryAsync();
                }

                await tx.CommitAsync();
                return true;
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        #endregion
    }
}
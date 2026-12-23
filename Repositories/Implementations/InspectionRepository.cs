using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Npgsql;
using NpgsqlTypes;
using Repositories.Interfaces;
using Repositories.Models;

namespace Repositories.Implementations
{
    public class InspectionRepository : IInspectionRepository
    {
        #region Variable Declaration

        private readonly string _connectionString;

        #endregion

        #region Common

        public InspectionRepository(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") ?? string.Empty;
        }

        #endregion

        #region Functions

        public async Task<PagedResult<Inspection>> GetPagedAsync(
            int page,
            int pageSize,
            string? inspectionType,
            string? severityFilter)
        {
            var safePage = page < 1 ? 1 : page;
            var safeSize = pageSize < 1 ? 10 : (pageSize > 100 ? 100 : pageSize);
            var offset = (safePage - 1) * safeSize;

            var cleanType = string.IsNullOrWhiteSpace(inspectionType) ? null : inspectionType.Trim();
            string? severityJson = null;
            if (!string.IsNullOrWhiteSpace(severityFilter))
            {
                severityJson = JsonSerializer.Serialize(new[]
                {
                    new { severity = severityFilter.Trim() }
                });
            }

            const string countSql = @"
                SELECT COUNT(i.c_inspectionid)
                FROM t_inspection AS i
                WHERE (@inspectionType IS NULL OR i.c_inspectiontype = @inspectionType)
                  AND (@severityJson IS NULL OR i.c_damagelist @> @severityJson);";

            const string dataSql = @"
                SELECT
                    i.c_inspectionid,
                    i.c_bookingid,
                    i.c_vehicleid,
                    i.c_inspectedbyuserid,
                    i.c_inspectiontype,
                    i.c_odometerkm,
                    i.c_fuelpercent,
                    i.c_damagelist::TEXT,
                    i.c_photofiles::TEXT,
                    i.c_estimatedrepairtotal,
                    i.c_notes,
                    i.c_createdat,
                    b.c_bookingreference,
                    v.c_registrationnumber,
                    (v.c_brand || ' ' || v.c_modelname) AS c_vehicletitle,
                    u.c_fullname
                FROM t_inspection AS i
                INNER JOIN t_booking AS b
                    ON i.c_bookingid = b.c_bookingid
                INNER JOIN t_vehicle AS v
                    ON i.c_vehicleid = v.c_vehicleid
                INNER JOIN t_user AS u
                    ON i.c_inspectedbyuserid = u.c_userid
                WHERE (@inspectionType IS NULL OR i.c_inspectiontype = @inspectionType)
                  AND (@severityJson IS NULL OR i.c_damagelist @> @severityJson)
                ORDER BY i.c_createdat DESC, i.c_inspectionid DESC
                LIMIT @limit OFFSET @offset;";

            var items = new List<Inspection>();
            var total = 0;

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();

            await using (var countCmd = new NpgsqlCommand(countSql, conn))
            {
                countCmd.Parameters.Add(new NpgsqlParameter("@inspectionType", NpgsqlDbType.Varchar) { Value = (object?)cleanType ?? DBNull.Value });
                countCmd.Parameters.Add(new NpgsqlParameter("@severityJson", NpgsqlDbType.Jsonb) { Value = (object?)severityJson ?? DBNull.Value });
                var scalar = await countCmd.ExecuteScalarAsync();
                total = Convert.ToInt32(scalar);
            }

            await using (var dataCmd = new NpgsqlCommand(dataSql, conn))
            {
                dataCmd.Parameters.Add(new NpgsqlParameter("@inspectionType", NpgsqlDbType.Varchar) { Value = (object?)cleanType ?? DBNull.Value });
                dataCmd.Parameters.Add(new NpgsqlParameter("@severityJson", NpgsqlDbType.Jsonb) { Value = (object?)severityJson ?? DBNull.Value });
                dataCmd.Parameters.AddWithValue("@limit", safeSize);
                dataCmd.Parameters.AddWithValue("@offset", offset);

                await using var reader = await dataCmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    items.Add(MapInspection(reader));
                }
            }

            return new PagedResult<Inspection>(items, total, safePage, safeSize);
        }

        public async Task<List<Inspection>> GetByBookingIdAsync(int bookingId)
        {
            const string sql = @"
                SELECT
                    i.c_inspectionid,
                    i.c_bookingid,
                    i.c_vehicleid,
                    i.c_inspectedbyuserid,
                    i.c_inspectiontype,
                    i.c_odometerkm,
                    i.c_fuelpercent,
                    i.c_damagelist::TEXT,
                    i.c_photofiles::TEXT,
                    i.c_estimatedrepairtotal,
                    i.c_notes,
                    i.c_createdat,
                    b.c_bookingreference,
                    v.c_registrationnumber,
                    (v.c_brand || ' ' || v.c_modelname) AS c_vehicletitle,
                    u.c_fullname
                FROM t_inspection AS i
                INNER JOIN t_booking AS b
                    ON i.c_bookingid = b.c_bookingid
                INNER JOIN t_vehicle AS v
                    ON i.c_vehicleid = v.c_vehicleid
                INNER JOIN t_user AS u
                    ON i.c_inspectedbyuserid = u.c_userid
                WHERE (i.c_bookingid = @bookingId)
                ORDER BY i.c_createdat ASC, i.c_inspectionid ASC;";

            var list = new List<Inspection>();
            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@bookingId", bookingId);

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(MapInspection(reader));
            }

            return list;
        }

        public async Task<int> CreateAsync(Inspection inspection)
        {
            const string sql = @"
                INSERT INTO t_inspection
                (
                    c_bookingid,
                    c_vehicleid,
                    c_inspectedbyuserid,
                    c_inspectiontype,
                    c_odometerkm,
                    c_fuelpercent,
                    c_damagelist,
                    c_photofiles,
                    c_estimatedrepairtotal,
                    c_notes,
                    c_createdat
                )
                VALUES
                (
                    @bookingId,
                    @vehicleId,
                    @inspectedByUserId,
                    @inspectionType,
                    @odometerKm,
                    @fuelPercent,
                    @damageList,
                    @photoFiles,
                    @estimatedRepairTotal,
                    @notes,
                    CURRENT_TIMESTAMP
                )
                RETURNING c_inspectionid;";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);

            cmd.Parameters.AddWithValue("@bookingId", inspection.CBookingId);
            cmd.Parameters.AddWithValue("@vehicleId", inspection.CVehicleId);
            cmd.Parameters.AddWithValue("@inspectedByUserId", inspection.CInspectedByUserId);
            cmd.Parameters.AddWithValue("@inspectionType", inspection.CInspectionType.Trim());
            cmd.Parameters.AddWithValue("@odometerKm", Math.Max(0, inspection.COdometerKm));
            cmd.Parameters.AddWithValue("@fuelPercent", Math.Clamp(inspection.CFuelPercent, 0, 100));
            cmd.Parameters.Add(new NpgsqlParameter("@damageList", NpgsqlDbType.Jsonb)
            {
                Value = string.IsNullOrWhiteSpace(inspection.CDamageList) ? "[]" : inspection.CDamageList
            });
            cmd.Parameters.Add(new NpgsqlParameter("@photoFiles", NpgsqlDbType.Jsonb)
            {
                Value = string.IsNullOrWhiteSpace(inspection.CPhotoFiles) ? "[]" : inspection.CPhotoFiles
            });
            cmd.Parameters.AddWithValue("@estimatedRepairTotal", Math.Max(0m, inspection.CEstimatedRepairTotal));
            cmd.Parameters.AddWithValue("@notes", string.IsNullOrWhiteSpace(inspection.CNotes) ? DBNull.Value : inspection.CNotes.Trim());

            var scalar = await cmd.ExecuteScalarAsync();
            return Convert.ToInt32(scalar);
        }

        private static Inspection MapInspection(NpgsqlDataReader reader)
        {
            return new Inspection
            {
                CInspectionId = reader.GetInt32(0),
                CBookingId = reader.GetInt32(1),
                CVehicleId = reader.GetInt32(2),
                CInspectedByUserId = reader.GetInt32(3),
                CInspectionType = reader.GetString(4),
                COdometerKm = reader.GetInt32(5),
                CFuelPercent = reader.GetInt32(6),
                CDamageList = reader.GetString(7),
                CPhotoFiles = reader.GetString(8),
                CEstimatedRepairTotal = reader.GetDecimal(9),
                CNotes = reader.IsDBNull(10) ? null : reader.GetString(10),
                CCreatedAt = reader.GetFieldValue<DateTime>(11),
                BookingReference = reader.GetString(12),
                RegistrationNumber = reader.GetString(13),
                VehicleTitle = reader.GetString(14),
                InspectorName = reader.GetString(15)
            };
        }

        #endregion
    }
}
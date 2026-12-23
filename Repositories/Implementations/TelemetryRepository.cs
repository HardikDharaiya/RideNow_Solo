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
    public class TelemetryRepository : ITelemetryRepository
    {
        #region Variable Declaration

        private readonly string _connectionString;

        #endregion

        #region Common

        public TelemetryRepository(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") ?? string.Empty;
        }

        #endregion

        #region Functions

        public async Task<int> InsertBatchAsync(List<Telemetry> telemetryBatch)
        {
            if (telemetryBatch == null || telemetryBatch.Count == 0)
            {
                return 0;
            }

            const string sql = @"
                INSERT INTO t_telemetry
                (
                    c_vehicleid,
                    c_bookingid,
                    c_latitude,
                    c_longitude,
                    c_speedkmh,
                    c_headingdegrees,
                    c_fuelpercent,
                    c_odometerkm,
                    c_statusflag,
                    c_recordedat
                )
                VALUES
                (
                    @vehicleId,
                    @bookingId,
                    @latitude,
                    @longitude,
                    @speedKmh,
                    @headingDegrees,
                    @fuelPercent,
                    @odometerKm,
                    @statusFlag,
                    @recordedAt
                );";

            var insertedCount = 0;

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var tx = await conn.BeginTransactionAsync();

            try
            {
                foreach (var item in telemetryBatch)
                {
                    await using var cmd = new NpgsqlCommand(sql, conn, tx);
                    var recordedUtc = item.CRecordedAt.Kind == DateTimeKind.Utc
                        ? item.CRecordedAt
                        : item.CRecordedAt.ToUniversalTime();

                    cmd.Parameters.AddWithValue("@vehicleId", item.CVehicleId);
                    cmd.Parameters.Add(new NpgsqlParameter("@bookingId", NpgsqlDbType.Integer) { Value = (object?)item.CBookingId ?? DBNull.Value });
                    cmd.Parameters.AddWithValue("@latitude", Math.Clamp(item.CLatitude, -90.000000m, 90.000000m));
                    cmd.Parameters.AddWithValue("@longitude", Math.Clamp(item.CLongitude, -180.000000m, 180.000000m));
                    cmd.Parameters.AddWithValue("@speedKmh", Math.Clamp(item.CSpeedKmh, 0.00m, 300.00m));
                    cmd.Parameters.AddWithValue("@headingDegrees", Math.Clamp(item.CHeadingDegrees, 0, 360));
                    cmd.Parameters.AddWithValue("@fuelPercent", Math.Clamp(item.CFuelPercent, 0, 100));
                    cmd.Parameters.AddWithValue("@odometerKm", Math.Max(0, item.COdometerKm));
                    cmd.Parameters.AddWithValue("@statusFlag", string.IsNullOrWhiteSpace(item.CStatusFlag) ? "Normal" : item.CStatusFlag.Trim());
                    cmd.Parameters.Add(new NpgsqlParameter("@recordedAt", NpgsqlDbType.TimestampTz) { Value = recordedUtc });

                    await cmd.ExecuteNonQueryAsync();
                    insertedCount++;
                }

                await tx.CommitAsync();
                return insertedCount;
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public async Task<List<Telemetry>> GetLatestFleetPositionsFromDbAsync()
        {
            const string sql = @"
                SELECT
                    COALESCE(lt.c_telemetryid, 0) AS c_telemetryid,
                    v.c_vehicleid,
                    lt.c_bookingid,
                    COALESCE(lt.c_latitude, l.c_latitude) AS c_latitude,
                    COALESCE(lt.c_longitude, l.c_longitude) AS c_longitude,
                    COALESCE(lt.c_speedkmh, 0.00) AS c_speedkmh,
                    COALESCE(lt.c_headingdegrees, 0) AS c_headingdegrees,
                    COALESCE(lt.c_fuelpercent, v.c_fuelpercent) AS c_fuelpercent,
                    COALESCE(lt.c_odometerkm, v.c_mileagekm) AS c_odometerkm,
                    COALESCE(lt.c_statusflag, 'Normal') AS c_statusflag,
                    COALESCE(lt.c_recordedat, CURRENT_TIMESTAMP) AS c_recordedat,
                    v.c_registrationnumber,
                    v.c_brand,
                    v.c_modelname,
                    v.c_status,
                    c.c_categoryname,
                    l.c_city
                FROM t_vehicle AS v
                INNER JOIN t_category AS c
                    ON v.c_categoryid = c.c_categoryid
                INNER JOIN t_location AS l
                    ON v.c_locationid = l.c_locationid
                LEFT JOIN
                (
                    SELECT DISTINCT ON (t.c_vehicleid)
                        t.c_telemetryid,
                        t.c_vehicleid,
                        t.c_bookingid,
                        t.c_latitude,
                        t.c_longitude,
                        t.c_speedkmh,
                        t.c_headingdegrees,
                        t.c_fuelpercent,
                        t.c_odometerkm,
                        t.c_statusflag,
                        t.c_recordedat
                    FROM t_telemetry AS t
                    ORDER BY t.c_vehicleid ASC, t.c_recordedat DESC, t.c_telemetryid DESC
                ) AS lt
                    ON v.c_vehicleid = lt.c_vehicleid
                WHERE (v.c_isactive = TRUE)
                ORDER BY v.c_vehicleid ASC;";

            var list = new List<Telemetry>();
            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(new Telemetry
                {
                    CTelemetryId = reader.GetInt64(0),
                    CVehicleId = reader.GetInt32(1),
                    CBookingId = reader.IsDBNull(2) ? null : reader.GetInt32(2),
                    CLatitude = reader.GetDecimal(3),
                    CLongitude = reader.GetDecimal(4),
                    CSpeedKmh = reader.GetDecimal(5),
                    CHeadingDegrees = reader.GetInt32(6),
                    CFuelPercent = reader.GetInt32(7),
                    COdometerKm = reader.GetInt32(8),
                    CStatusFlag = reader.GetString(9),
                    CRecordedAt = reader.GetFieldValue<DateTime>(10),
                    RegistrationNumber = reader.GetString(11),
                    VehicleBrand = reader.GetString(12),
                    VehicleModelName = reader.GetString(13),
                    VehicleStatus = reader.GetString(14),
                    CategoryName = reader.GetString(15),
                    CurrentCity = reader.GetString(16)
                });
            }

            return list;
        }

        public async Task<List<Telemetry>> GetVehicleTrailAsync(int vehicleId, int limit = 50)
        {
            var safeLimit = limit < 1 ? 20 : (limit > 200 ? 200 : limit);

            const string sql = @"
                SELECT
                    t.c_telemetryid,
                    t.c_vehicleid,
                    t.c_bookingid,
                    t.c_latitude,
                    t.c_longitude,
                    t.c_speedkmh,
                    t.c_headingdegrees,
                    t.c_fuelpercent,
                    t.c_odometerkm,
                    t.c_statusflag,
                    t.c_recordedat
                FROM t_telemetry AS t
                WHERE (t.c_vehicleid = @vehicleId)
                ORDER BY t.c_recordedat DESC, t.c_telemetryid DESC
                LIMIT @limit;";

            var trail = new List<Telemetry>();
            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@vehicleId", vehicleId);
            cmd.Parameters.AddWithValue("@limit", safeLimit);

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                trail.Add(new Telemetry
                {
                    CTelemetryId = reader.GetInt64(0),
                    CVehicleId = reader.GetInt32(1),
                    CBookingId = reader.IsDBNull(2) ? null : reader.GetInt32(2),
                    CLatitude = reader.GetDecimal(3),
                    CLongitude = reader.GetDecimal(4),
                    CSpeedKmh = reader.GetDecimal(5),
                    CHeadingDegrees = reader.GetInt32(6),
                    CFuelPercent = reader.GetInt32(7),
                    COdometerKm = reader.GetInt32(8),
                    CStatusFlag = reader.GetString(9),
                    CRecordedAt = reader.GetFieldValue<DateTime>(10)
                });
            }

            return trail;
        }

        #endregion
    }
}
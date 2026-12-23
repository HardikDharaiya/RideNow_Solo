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
    public class LookupRepository : ILookupRepository
    {
        #region Variable Declaration

        private readonly string _connectionString;

        #endregion

        #region Common

        public LookupRepository(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") ?? string.Empty;
        }

        #endregion

        #region Functions

        public async Task<bool> CheckDatabaseHealthAsync()
        {
            const string sql = "SELECT 1;";
            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            var scalar = await cmd.ExecuteScalarAsync();
            return Convert.ToInt32(scalar) == 1;
        }

        public async Task<List<string>> GetActiveCitiesAsync()
        {
            const string sql = @"
                SELECT DISTINCT l.c_city
                FROM t_location AS l
                WHERE (l.c_isactive = TRUE)
                ORDER BY l.c_city ASC;";

            var cities = new List<string>();
            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                cities.Add(reader.GetString(0));
            }

            return cities;
        }

        public async Task<List<Vehicle>> GetVehiclesByIdsAsync(List<int> vehicleIds)
        {
            var vehicles = new List<Vehicle>();
            if (vehicleIds == null || vehicleIds.Count == 0)
            {
                return vehicles;
            }

            const string sql = @"
                SELECT
                    vw.c_vehicleid,
                    vw.c_registrationnumber,
                    vw.c_brand,
                    vw.c_modelname,
                    vw.c_manufactureyear,
                    vw.c_color,
                    vw.c_status,
                    vw.c_mileagekm,
                    vw.c_fuelpercent,
                    vw.c_primaryimage,
                    vw.c_specs::TEXT,
                    vw.c_features::TEXT,
                    vw.c_categoryid,
                    vw.c_categoryname,
                    vw.c_depositpercent,
                    vw.c_locationid,
                    vw.c_locationname,
                    vw.c_city,
                    vw.c_hourlyrate,
                    vw.c_dailyrate,
                    vw.c_weeklyrate,
                    vw.c_extrakmrate,
                    vw.c_includedkmperday,
                    vw.c_avgrating,
                    vw.c_reviewcount
                FROM vw_vehicleavailability AS vw
                WHERE (vw.c_vehicleid = ANY(@ids));";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            var idsParam = new NpgsqlParameter("@ids", NpgsqlDbType.Array | NpgsqlDbType.Integer)
            {
                Value = vehicleIds.ToArray()
            };
            cmd.Parameters.Add(idsParam);

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var item = new Vehicle
                {
                    CVehicleId = reader.GetInt32(0),
                    CRegistrationNumber = reader.GetString(1),
                    CBrand = reader.GetString(2),
                    CModelName = reader.GetString(3),
                    CManufactureYear = reader.GetInt32(4),
                    CColor = reader.GetString(5),
                    CStatus = reader.GetString(6),
                    CMileageKm = reader.GetInt32(7),
                    CFuelPercent = reader.GetInt32(8),
                    CPrimaryImage = reader.IsDBNull(9) ? null : reader.GetString(9),
                    CSpecs = reader.GetString(10),
                    CFeatures = reader.GetString(11),
                    CCategoryId = reader.GetInt32(12),
                    CategoryName = reader.GetString(13),
                    DepositPercent = reader.GetDecimal(14),
                    CLocationId = reader.GetInt32(15),
                    LocationName = reader.GetString(16),
                    City = reader.GetString(17),
                    HourlyRate = reader.GetDecimal(18),
                    DailyRate = reader.GetDecimal(19),
                    WeeklyRate = reader.GetDecimal(20),
                    ExtraKmRate = reader.GetDecimal(21),
                    IncludedKmPerDay = reader.GetInt32(22),
                    AvgRating = reader.GetDecimal(23),
                    ReviewCount = reader.GetInt32(24)
                };
                vehicles.Add(item);
            }

            return vehicles;
        }

        #endregion
    }
}
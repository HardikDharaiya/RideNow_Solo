using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Npgsql;
using Repositories.Interfaces;
using Repositories.Models;

namespace Repositories.Implementations
{
    public class LocationRepository : ILocationRepository
    {
        #region Variable Declaration

        private readonly string _connectionString;

        #endregion

        #region Common

        public LocationRepository(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") ?? string.Empty;
        }

        #endregion

        #region Functions

        public async Task<List<Location>> GetAllActiveAsync()
        {
            const string sql = @"
                SELECT
                    l.c_locationid,
                    l.c_locationname,
                    l.c_city,
                    l.c_address,
                    l.c_pincode,
                    l.c_latitude,
                    l.c_longitude,
                    l.c_contactphone,
                    l.c_isactive,
                    l.c_createdat
                FROM t_location AS l
                WHERE (l.c_isactive = TRUE)
                ORDER BY l.c_city ASC, l.c_locationname ASC;";

            var list = new List<Location>();
            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(MapLocation(reader));
            }

            return list;
        }

        public async Task<List<Location>> GetByCityAsync(string city)
        {
            const string sql = @"
                SELECT
                    l.c_locationid,
                    l.c_locationname,
                    l.c_city,
                    l.c_address,
                    l.c_pincode,
                    l.c_latitude,
                    l.c_longitude,
                    l.c_contactphone,
                    l.c_isactive,
                    l.c_createdat
                FROM t_location AS l
                WHERE (l.c_isactive = TRUE AND LOWER(l.c_city) = LOWER(@city))
                ORDER BY l.c_locationname ASC;";

            var list = new List<Location>();
            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@city", city.Trim());
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(MapLocation(reader));
            }

            return list;
        }

        public async Task<Location?> GetByIdAsync(int locationId)
        {
            const string sql = @"
                SELECT
                    l.c_locationid,
                    l.c_locationname,
                    l.c_city,
                    l.c_address,
                    l.c_pincode,
                    l.c_latitude,
                    l.c_longitude,
                    l.c_contactphone,
                    l.c_isactive,
                    l.c_createdat
                FROM t_location AS l
                WHERE (l.c_locationid = @locationId)
                LIMIT 1;";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@locationId", locationId);
            await using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return MapLocation(reader);
            }

            return null;
        }

        public async Task<int> CreateAsync(Location location)
        {
            const string sql = @"
                INSERT INTO t_location
                (
                    c_locationname,
                    c_city,
                    c_address,
                    c_pincode,
                    c_latitude,
                    c_longitude,
                    c_contactphone,
                    c_isactive
                )
                VALUES
                (
                    @locationName,
                    @city,
                    @address,
                    @pinCode,
                    @latitude,
                    @longitude,
                    @contactPhone,
                    TRUE
                )
                RETURNING c_locationid;";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@locationName", location.CLocationName.Trim());
            cmd.Parameters.AddWithValue("@city", location.CCity.Trim());
            cmd.Parameters.AddWithValue("@address", location.CAddress.Trim());
            cmd.Parameters.AddWithValue("@pinCode", location.CPinCode.Trim());
            cmd.Parameters.AddWithValue("@latitude", location.CLatitude);
            cmd.Parameters.AddWithValue("@longitude", location.CLongitude);
            cmd.Parameters.AddWithValue("@contactPhone", location.CContactPhone.Trim());

            var scalar = await cmd.ExecuteScalarAsync();
            return Convert.ToInt32(scalar);
        }

        public async Task<bool> UpdateAsync(Location location)
        {
            const string sql = @"
                UPDATE t_location
                SET
                    c_locationname = @locationName,
                    c_city = @city,
                    c_address = @address,
                    c_pincode = @pinCode,
                    c_latitude = @latitude,
                    c_longitude = @longitude,
                    c_contactphone = @contactPhone,
                    c_isactive = @isActive
                WHERE (c_locationid = @locationId);";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@locationId", location.CLocationId);
            cmd.Parameters.AddWithValue("@locationName", location.CLocationName.Trim());
            cmd.Parameters.AddWithValue("@city", location.CCity.Trim());
            cmd.Parameters.AddWithValue("@address", location.CAddress.Trim());
            cmd.Parameters.AddWithValue("@pinCode", location.CPinCode.Trim());
            cmd.Parameters.AddWithValue("@latitude", location.CLatitude);
            cmd.Parameters.AddWithValue("@longitude", location.CLongitude);
            cmd.Parameters.AddWithValue("@contactPhone", location.CContactPhone.Trim());
            cmd.Parameters.AddWithValue("@isActive", location.CIsActive);

            var affected = await cmd.ExecuteNonQueryAsync();
            return affected > 0;
        }

        public async Task<bool> DeleteAsync(int locationId)
        {
            const string sql = @"
                UPDATE t_location
                SET c_isactive = FALSE
                WHERE (c_locationid = @locationId);";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@locationId", locationId);

            var affected = await cmd.ExecuteNonQueryAsync();
            return affected > 0;
        }

        private static Location MapLocation(NpgsqlDataReader reader)
        {
            return new Location
            {
                CLocationId = reader.GetInt32(0),
                CLocationName = reader.GetString(1),
                CCity = reader.GetString(2),
                CAddress = reader.GetString(3),
                CPinCode = reader.GetString(4),
                CLatitude = reader.GetDecimal(5),
                CLongitude = reader.GetDecimal(6),
                CContactPhone = reader.GetString(7),
                CIsActive = reader.GetBoolean(8),
                CCreatedAt = reader.GetFieldValue<DateTime>(9)
            };
        }

        #endregion
    }
}
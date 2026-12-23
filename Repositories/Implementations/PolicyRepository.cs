using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Npgsql;
using Repositories.Interfaces;
using Repositories.Models;

namespace Repositories.Implementations
{
    public class PolicyRepository : IPolicyRepository
    {
        #region Variable Declaration

        private readonly string _connectionString;

        #endregion

        #region Common

        public PolicyRepository(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") ?? string.Empty;
        }

        #endregion

        #region Functions

        public async Task<List<Policy>> GetAllPoliciesAsync()
        {
            const string sql = @"
                SELECT
                    p.c_policyid,
                    p.c_policykey,
                    p.c_policyvalue,
                    p.c_description,
                    p.c_updatedat
                FROM t_policy AS p
                ORDER BY p.c_policyid ASC;";

            var list = new List<Policy>();
            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(MapPolicy(reader));
            }

            return list;
        }

        public async Task<Policy?> GetByKeyAsync(string policyKey)
        {
            const string sql = @"
                SELECT
                    p.c_policyid,
                    p.c_policykey,
                    p.c_policyvalue,
                    p.c_description,
                    p.c_updatedat
                FROM t_policy AS p
                WHERE (UPPER(p.c_policykey) = UPPER(@policyKey))
                LIMIT 1;";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@policyKey", policyKey.Trim());
            await using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return MapPolicy(reader);
            }

            return null;
        }

        public async Task<string?> GetValueByKeyAsync(string policyKey)
        {
            const string sql = @"
                SELECT p.c_policyvalue
                FROM t_policy AS p
                WHERE (UPPER(p.c_policykey) = UPPER(@policyKey))
                LIMIT 1;";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@policyKey", policyKey.Trim());
            var scalar = await cmd.ExecuteScalarAsync();
            return scalar == null || scalar == DBNull.Value ? null : Convert.ToString(scalar);
        }

        public async Task<bool> UpdatePolicyValueAsync(string policyKey, string policyValue)
        {
            const string sql = @"
                UPDATE t_policy
                SET
                    c_policyvalue = @policyValue,
                    c_updatedat = CURRENT_TIMESTAMP
                WHERE (UPPER(c_policykey) = UPPER(@policyKey));";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@policyKey", policyKey.Trim());
            cmd.Parameters.AddWithValue("@policyValue", policyValue.Trim());

            var affected = await cmd.ExecuteNonQueryAsync();
            return affected > 0;
        }

        private static Policy MapPolicy(NpgsqlDataReader reader)
        {
            return new Policy
            {
                CPolicyId = reader.GetInt32(0),
                CPolicyKey = reader.GetString(1),
                CPolicyValue = reader.GetString(2),
                CDescription = reader.GetString(3),
                CUpdatedAt = reader.GetFieldValue<DateTime>(4)
            };
        }

        #endregion
    }
}
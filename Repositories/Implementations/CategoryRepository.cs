using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Npgsql;
using Repositories.Interfaces;
using Repositories.Models;

namespace Repositories.Implementations
{
    public class CategoryRepository : ICategoryRepository
    {
        #region Variable Declaration

        private readonly string _connectionString;

        #endregion

        #region Common

        public CategoryRepository(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") ?? string.Empty;
        }

        #endregion

        #region Functions

        public async Task<List<Category>> GetAllActiveAsync()
        {
            const string sql = @"
                SELECT
                    c.c_categoryid,
                    c.c_categoryname,
                    c.c_description,
                    c.c_depositpercent,
                    c.c_isactive,
                    c.c_createdat
                FROM t_category AS c
                WHERE (c.c_isactive = TRUE)
                ORDER BY c.c_categoryid ASC;";

            var list = new List<Category>();
            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(MapCategory(reader));
            }

            return list;
        }

        public async Task<Category?> GetByIdAsync(int categoryId)
        {
            const string sql = @"
                SELECT
                    c.c_categoryid,
                    c.c_categoryname,
                    c.c_description,
                    c.c_depositpercent,
                    c.c_isactive,
                    c.c_createdat
                FROM t_category AS c
                WHERE (c.c_categoryid = @categoryId)
                LIMIT 1;";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@categoryId", categoryId);
            await using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return MapCategory(reader);
            }

            return null;
        }

        public async Task<int> CreateAsync(Category category)
        {
            const string sql = @"
                INSERT INTO t_category
                (
                    c_categoryname,
                    c_description,
                    c_depositpercent,
                    c_isactive
                )
                VALUES
                (
                    @categoryName,
                    @description,
                    @depositPercent,
                    TRUE
                )
                RETURNING c_categoryid;";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@categoryName", category.CCategoryName.Trim());
            cmd.Parameters.AddWithValue("@description", category.CDescription.Trim());
            cmd.Parameters.AddWithValue("@depositPercent", category.CDepositPercent);

            var scalar = await cmd.ExecuteScalarAsync();
            return Convert.ToInt32(scalar);
        }

        public async Task<bool> UpdateAsync(Category category)
        {
            const string sql = @"
                UPDATE t_category
                SET
                    c_categoryname = @categoryName,
                    c_description = @description,
                    c_depositpercent = @depositPercent,
                    c_isactive = @isActive
                WHERE (c_categoryid = @categoryId);";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@categoryId", category.CCategoryId);
            cmd.Parameters.AddWithValue("@categoryName", category.CCategoryName.Trim());
            cmd.Parameters.AddWithValue("@description", category.CDescription.Trim());
            cmd.Parameters.AddWithValue("@depositPercent", category.CDepositPercent);
            cmd.Parameters.AddWithValue("@isActive", category.CIsActive);

            var affected = await cmd.ExecuteNonQueryAsync();
            return affected > 0;
        }

        public async Task<bool> DeleteAsync(int categoryId)
        {
            const string sql = @"
                UPDATE t_category
                SET c_isactive = FALSE
                WHERE (c_categoryid = @categoryId);";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@categoryId", categoryId);

            var affected = await cmd.ExecuteNonQueryAsync();
            return affected > 0;
        }

        private static Category MapCategory(NpgsqlDataReader reader)
        {
            return new Category
            {
                CCategoryId = reader.GetInt32(0),
                CCategoryName = reader.GetString(1),
                CDescription = reader.GetString(2),
                CDepositPercent = reader.GetDecimal(3),
                CIsActive = reader.GetBoolean(4),
                CCreatedAt = reader.GetFieldValue<DateTime>(5)
            };
        }

        #endregion
    }
}
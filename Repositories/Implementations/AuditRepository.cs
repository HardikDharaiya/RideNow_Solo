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
    public class AuditRepository : IAuditRepository
    {
        #region Variable Declaration

        private readonly string _connectionString;

        #endregion

        #region Common

        public AuditRepository(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") ?? string.Empty;
        }

        #endregion

        #region Functions

        public async Task<int> WriteAuditLogAsync(AuditLog auditLog)
        {
            const string sql = @"
                INSERT INTO t_auditlog
                (
                    c_userid,
                    c_action,
                    c_entityname,
                    c_entityid,
                    c_oldvalues,
                    c_newvalues,
                    c_ipaddress,
                    c_correlationid,
                    c_createdat
                )
                VALUES
                (
                    @userId,
                    @action,
                    @entityName,
                    @entityId,
                    @oldValues,
                    @newValues,
                    @ipAddress,
                    @correlationId,
                    CURRENT_TIMESTAMP
                )
                RETURNING c_auditlogid;";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);

            cmd.Parameters.AddWithValue("@userId", (object?)auditLog.CUserId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@action", auditLog.CAction);
            cmd.Parameters.AddWithValue("@entityName", auditLog.CEntityName);
            cmd.Parameters.AddWithValue("@entityId", (object?)auditLog.CEntityId ?? DBNull.Value);

            var oldParam = new NpgsqlParameter("@oldValues", NpgsqlDbType.Jsonb)
            {
                Value = string.IsNullOrWhiteSpace(auditLog.COldValues) ? DBNull.Value : auditLog.COldValues
            };
            cmd.Parameters.Add(oldParam);

            var newParam = new NpgsqlParameter("@newValues", NpgsqlDbType.Jsonb)
            {
                Value = string.IsNullOrWhiteSpace(auditLog.CNewValues) ? DBNull.Value : auditLog.CNewValues
            };
            cmd.Parameters.Add(newParam);

            cmd.Parameters.AddWithValue("@ipAddress", (object?)auditLog.CIpAddress ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@correlationId", (object?)auditLog.CCorrelationId ?? DBNull.Value);

            var scalar = await cmd.ExecuteScalarAsync();
            return Convert.ToInt32(scalar);
        }

        public async Task<PagedResult<AuditLog>> GetPagedAsync(int page, int pageSize, string? entityName, string? actionFilter)
        {
            var safePage = page < 1 ? 1 : page;
            var safePageSize = pageSize < 1 ? 20 : (pageSize > 100 ? 100 : pageSize);
            var offset = (safePage - 1) * safePageSize;

            const string countSql = @"
                SELECT COUNT(a.c_auditlogid)
                FROM t_auditlog AS a
                WHERE (@entityName IS NULL OR a.c_entityname = @entityName)
                  AND (@actionFilter IS NULL OR a.c_action ILIKE @actionPattern);";

            const string dataSql = @"
                SELECT
                    a.c_auditlogid,
                    a.c_userid,
                    a.c_action,
                    a.c_entityname,
                    a.c_entityid,
                    a.c_oldvalues::TEXT,
                    a.c_newvalues::TEXT,
                    a.c_ipaddress,
                    a.c_correlationid,
                    a.c_createdat,
                    u.c_fullname,
                    u.c_email
                FROM t_auditlog AS a
                LEFT JOIN t_user AS u
                    ON a.c_userid = u.c_userid
                WHERE (@entityName IS NULL OR a.c_entityname = @entityName)
                  AND (@actionFilter IS NULL OR a.c_action ILIKE @actionPattern)
                ORDER BY a.c_createdat DESC, a.c_auditlogid DESC
                LIMIT @limit OFFSET @offset;";

            var items = new List<AuditLog>();
            var total = 0;

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();

            var cleanEntity = string.IsNullOrWhiteSpace(entityName) ? null : entityName.Trim();
            var cleanAction = string.IsNullOrWhiteSpace(actionFilter) ? null : actionFilter.Trim();

            await using (var countCmd = new NpgsqlCommand(countSql, conn))
            {
                countCmd.Parameters.Add(new NpgsqlParameter("@entityName", NpgsqlDbType.Varchar) { Value = (object?)cleanEntity ?? DBNull.Value });
                countCmd.Parameters.Add(new NpgsqlParameter("@actionFilter", NpgsqlDbType.Varchar) { Value = (object?)cleanAction ?? DBNull.Value });
                countCmd.Parameters.Add(new NpgsqlParameter("@actionPattern", NpgsqlDbType.Varchar) { Value = cleanAction == null ? DBNull.Value : $"%{cleanAction}%" });
                var scalar = await countCmd.ExecuteScalarAsync();
                total = Convert.ToInt32(scalar);
            }

            await using (var dataCmd = new NpgsqlCommand(dataSql, conn))
            {
                dataCmd.Parameters.Add(new NpgsqlParameter("@entityName", NpgsqlDbType.Varchar) { Value = (object?)cleanEntity ?? DBNull.Value });
                dataCmd.Parameters.Add(new NpgsqlParameter("@actionFilter", NpgsqlDbType.Varchar) { Value = (object?)cleanAction ?? DBNull.Value });
                dataCmd.Parameters.Add(new NpgsqlParameter("@actionPattern", NpgsqlDbType.Varchar) { Value = cleanAction == null ? DBNull.Value : $"%{cleanAction}%" });
                dataCmd.Parameters.AddWithValue("@limit", safePageSize);
                dataCmd.Parameters.AddWithValue("@offset", offset);

                await using var reader = await dataCmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    var log = new AuditLog
                    {
                        CAuditLogId = reader.GetInt32(0),
                        CUserId = reader.IsDBNull(1) ? null : reader.GetInt32(1),
                        CAction = reader.GetString(2),
                        CEntityName = reader.GetString(3),
                        CEntityId = reader.IsDBNull(4) ? null : reader.GetString(4),
                        COldValues = reader.IsDBNull(5) ? null : reader.GetString(5),
                        CNewValues = reader.IsDBNull(6) ? null : reader.GetString(6),
                        CIpAddress = reader.IsDBNull(7) ? null : reader.GetString(7),
                        CCorrelationId = reader.IsDBNull(8) ? null : reader.GetString(8),
                        CCreatedAt = reader.GetFieldValue<DateTime>(9),
                        UserFullName = reader.IsDBNull(10) ? null : reader.GetString(10),
                        UserEmail = reader.IsDBNull(11) ? null : reader.GetString(11)
                    };
                    items.Add(log);
                }
            }

            return new PagedResult<AuditLog>(items, total, safePage, safePageSize);
        }

        #endregion
    }
}
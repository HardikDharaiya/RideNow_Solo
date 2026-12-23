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
    public class NotificationRepository : INotificationRepository
    {
        #region Variable Declaration

        private readonly string _connectionString;

        #endregion

        #region Common

        public NotificationRepository(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") ?? string.Empty;
        }

        #endregion

        #region Functions

        public async Task<int> CreateAsync(Notification notification)
        {
            const string sql = @"
                INSERT INTO t_notification
                (
                    c_userid,
                    c_targetrole,
                    c_eventtype,
                    c_title,
                    c_message,
                    c_isread,
                    c_createdat
                )
                VALUES
                (
                    @userId,
                    @targetRole,
                    @eventType,
                    @title,
                    @message,
                    FALSE,
                    CURRENT_TIMESTAMP
                )
                RETURNING c_notificationid;";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);

            cmd.Parameters.Add(new NpgsqlParameter("@userId", NpgsqlDbType.Integer) { Value = (object?)notification.CUserId ?? DBNull.Value });
            cmd.Parameters.AddWithValue("@targetRole", string.IsNullOrWhiteSpace(notification.CTargetRole) ? "Customer" : notification.CTargetRole.Trim());
            cmd.Parameters.AddWithValue("@eventType", notification.CEventType.Trim());
            cmd.Parameters.AddWithValue("@title", notification.CTitle.Trim());
            cmd.Parameters.AddWithValue("@message", notification.CMessage.Trim());

            var scalar = await cmd.ExecuteScalarAsync();
            return Convert.ToInt32(scalar);
        }

        public async Task<PagedResult<Notification>> GetPagedForUserAsync(
            int userId,
            string userRole,
            int page,
            int pageSize,
            bool? unreadOnly)
        {
            var safePage = page < 1 ? 1 : page;
            var safeSize = pageSize < 1 ? 10 : (pageSize > 100 ? 100 : pageSize);
            var offset = (safePage - 1) * safeSize;
            var isAdmin = string.Equals(userRole, "Admin", StringComparison.OrdinalIgnoreCase);

            const string countSql = @"
                SELECT COUNT(n.c_notificationid)
                FROM t_notification AS n
                WHERE
                (
                    n.c_userid = @userId
                    OR (n.c_userid IS NULL AND n.c_targetrole = 'All')
                    OR (@isAdmin = TRUE AND n.c_userid IS NULL AND n.c_targetrole = 'Admin')
                )
                AND (@unreadOnly IS NULL OR n.c_isread = FALSE);";

            const string dataSql = @"
                SELECT
                    n.c_notificationid,
                    n.c_userid,
                    n.c_targetrole,
                    n.c_eventtype,
                    n.c_title,
                    n.c_message,
                    n.c_isread,
                    n.c_createdat
                FROM t_notification AS n
                WHERE
                (
                    n.c_userid = @userId
                    OR (n.c_userid IS NULL AND n.c_targetrole = 'All')
                    OR (@isAdmin = TRUE AND n.c_userid IS NULL AND n.c_targetrole = 'Admin')
                )
                AND (@unreadOnly IS NULL OR n.c_isread = FALSE)
                ORDER BY n.c_isread ASC, n.c_createdat DESC, n.c_notificationid DESC
                LIMIT @limit OFFSET @offset;";

            var items = new List<Notification>();
            var total = 0;

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();

            await using (var countCmd = new NpgsqlCommand(countSql, conn))
            {
                countCmd.Parameters.AddWithValue("@userId", userId);
                countCmd.Parameters.AddWithValue("@isAdmin", isAdmin);
                countCmd.Parameters.Add(new NpgsqlParameter("@unreadOnly", NpgsqlDbType.Boolean) { Value = unreadOnly == true ? true : DBNull.Value });
                var scalar = await countCmd.ExecuteScalarAsync();
                total = Convert.ToInt32(scalar);
            }

            await using (var dataCmd = new NpgsqlCommand(dataSql, conn))
            {
                dataCmd.Parameters.AddWithValue("@userId", userId);
                dataCmd.Parameters.AddWithValue("@isAdmin", isAdmin);
                dataCmd.Parameters.Add(new NpgsqlParameter("@unreadOnly", NpgsqlDbType.Boolean) { Value = unreadOnly == true ? true : DBNull.Value });
                dataCmd.Parameters.AddWithValue("@limit", safeSize);
                dataCmd.Parameters.AddWithValue("@offset", offset);

                await using var reader = await dataCmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    items.Add(new Notification
                    {
                        CNotificationId = reader.GetInt32(0),
                        CUserId = reader.IsDBNull(1) ? null : reader.GetInt32(1),
                        CTargetRole = reader.GetString(2),
                        CEventType = reader.GetString(3),
                        CTitle = reader.GetString(4),
                        CMessage = reader.GetString(5),
                        CIsRead = reader.GetBoolean(6),
                        CCreatedAt = reader.GetFieldValue<DateTime>(7)
                    });
                }
            }

            return new PagedResult<Notification>(items, total, safePage, safeSize);
        }

        public async Task<int> GetUnreadCountAsync(int userId, string userRole)
        {
            var isAdmin = string.Equals(userRole, "Admin", StringComparison.OrdinalIgnoreCase);

            const string sql = @"
                SELECT COUNT(n.c_notificationid)
                FROM t_notification AS n
                WHERE (n.c_isread = FALSE)
                  AND
                  (
                      n.c_userid = @userId
                      OR (n.c_userid IS NULL AND n.c_targetrole = 'All')
                      OR (@isAdmin = TRUE AND n.c_userid IS NULL AND n.c_targetrole = 'Admin')
                  );";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@userId", userId);
            cmd.Parameters.AddWithValue("@isAdmin", isAdmin);

            var scalar = await cmd.ExecuteScalarAsync();
            return Convert.ToInt32(scalar);
        }

        public async Task<bool> MarkAsReadAsync(int notificationId, int userId, string userRole)
        {
            var isAdmin = string.Equals(userRole, "Admin", StringComparison.OrdinalIgnoreCase);

            const string sql = @"
                UPDATE t_notification
                SET c_isread = TRUE
                WHERE (c_notificationid = @notificationId)
                  AND
                  (
                      c_userid = @userId
                      OR (c_userid IS NULL AND c_targetrole = 'All')
                      OR (@isAdmin = TRUE AND c_userid IS NULL AND c_targetrole = 'Admin')
                  );";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@notificationId", notificationId);
            cmd.Parameters.AddWithValue("@userId", userId);
            cmd.Parameters.AddWithValue("@isAdmin", isAdmin);

            var affected = await cmd.ExecuteNonQueryAsync();
            return affected > 0;
        }

        public async Task<int> MarkAllAsReadAsync(int userId, string userRole)
        {
            var isAdmin = string.Equals(userRole, "Admin", StringComparison.OrdinalIgnoreCase);

            const string sql = @"
                UPDATE t_notification
                SET c_isread = TRUE
                WHERE (c_isread = FALSE)
                  AND
                  (
                      c_userid = @userId
                      OR (c_userid IS NULL AND c_targetrole = 'All')
                      OR (@isAdmin = TRUE AND c_userid IS NULL AND c_targetrole = 'Admin')
                  );";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@userId", userId);
            cmd.Parameters.AddWithValue("@isAdmin", isAdmin);

            return await cmd.ExecuteNonQueryAsync();
        }

        #endregion
    }
}
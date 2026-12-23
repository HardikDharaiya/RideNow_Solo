using System;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Npgsql;
using NpgsqlTypes;
using Repositories.Interfaces;
using Repositories.Models;

namespace Repositories.Implementations
{
    public class UserRepository : IUserRepository
    {
        #region Variable Declaration

        private readonly string _connectionString;

        #endregion

        #region Common

        public UserRepository(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") ?? string.Empty;
        }

        #endregion

        #region Functions

        public async Task<User?> GetByEmailAsync(string email)
        {
            const string sql = @"
                SELECT
                    u.c_userid,
                    u.c_fullname,
                    u.c_email,
                    u.c_passwordhash,
                    u.c_mobile,
                    u.c_role,
                    u.c_dateofbirth,
                    u.c_drivinglicensenumber,
                    u.c_licenseexpiry,
                    u.c_address,
                    u.c_profileimage,
                    u.c_failedloginattempts,
                    u.c_lockoutend,
                    u.c_isactive,
                    u.c_createdat,
                    u.c_updatedat
                FROM t_user AS u
                WHERE (LOWER(u.c_email) = LOWER(@email))
                LIMIT 1;";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@email", email.Trim());

            await using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return MapUser(reader);
            }

            return null;
        }

        public async Task<User?> GetByIdAsync(int userId)
        {
            const string sql = @"
                SELECT
                    u.c_userid,
                    u.c_fullname,
                    u.c_email,
                    u.c_passwordhash,
                    u.c_mobile,
                    u.c_role,
                    u.c_dateofbirth,
                    u.c_drivinglicensenumber,
                    u.c_licenseexpiry,
                    u.c_address,
                    u.c_profileimage,
                    u.c_failedloginattempts,
                    u.c_lockoutend,
                    u.c_isactive,
                    u.c_createdat,
                    u.c_updatedat
                FROM t_user AS u
                WHERE (u.c_userid = @userId)
                LIMIT 1;";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@userId", userId);

            await using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return MapUser(reader);
            }

            return null;
        }

        public async Task<int> CreateUserAsync(User user)
        {
            const string sql = @"
                INSERT INTO t_user
                (
                    c_fullname,
                    c_email,
                    c_passwordhash,
                    c_mobile,
                    c_role,
                    c_dateofbirth,
                    c_drivinglicensenumber,
                    c_licenseexpiry,
                    c_address,
                    c_profileimage,
                    c_isactive
                )
                VALUES
                (
                    @fullName,
                    @email,
                    @passwordHash,
                    @mobile,
                    @role,
                    @dateOfBirth,
                    @drivingLicense,
                    @licenseExpiry,
                    @address,
                    @profileImage,
                    TRUE
                )
                RETURNING c_userid;";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);

            cmd.Parameters.AddWithValue("@fullName", user.CFullName.Trim());
            cmd.Parameters.AddWithValue("@email", user.CEmail.Trim().ToLowerInvariant());
            cmd.Parameters.AddWithValue("@passwordHash", user.CPasswordHash);
            cmd.Parameters.AddWithValue("@mobile", user.CMobile.Trim());
            cmd.Parameters.AddWithValue("@role", string.IsNullOrWhiteSpace(user.CRole) ? "Customer" : user.CRole);
            cmd.Parameters.Add(new NpgsqlParameter("@dateOfBirth", NpgsqlDbType.Date) { Value = user.CDateOfBirth.HasValue ? user.CDateOfBirth.Value.Date : DBNull.Value });
            cmd.Parameters.AddWithValue("@drivingLicense", string.IsNullOrWhiteSpace(user.CDrivingLicenseNumber) ? DBNull.Value : user.CDrivingLicenseNumber.Trim().ToUpperInvariant());
            cmd.Parameters.Add(new NpgsqlParameter("@licenseExpiry", NpgsqlDbType.Date) { Value = user.CLicenseExpiry.HasValue ? user.CLicenseExpiry.Value.Date : DBNull.Value });
            cmd.Parameters.AddWithValue("@address", string.IsNullOrWhiteSpace(user.CAddress) ? DBNull.Value : user.CAddress.Trim());
            cmd.Parameters.AddWithValue("@profileImage", string.IsNullOrWhiteSpace(user.CProfileImage) ? DBNull.Value : user.CProfileImage);

            try
            {
                var scalar = await cmd.ExecuteScalarAsync();
                return Convert.ToInt32(scalar);
            }
            catch (PostgresException pgEx) when (pgEx.SqlState == "23505")
            {
                throw new BusinessRuleException(MessageConstants.DuplicateEmailAddress, 409);
            }
        }

        public async Task<bool> UpdateProfileAsync(int userId, ProfileUpdateRequest request)
        {
            const string sql = @"
                UPDATE t_user
                SET
                    c_fullname = @fullName,
                    c_mobile = @mobile,
                    c_dateofbirth = @dateOfBirth,
                    c_drivinglicensenumber = @drivingLicense,
                    c_licenseexpiry = @licenseExpiry,
                    c_address = @address,
                    c_updatedat = CURRENT_TIMESTAMP
                WHERE (c_userid = @userId AND c_isactive = TRUE);";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);

            cmd.Parameters.AddWithValue("@userId", userId);
            cmd.Parameters.AddWithValue("@fullName", request.FullName.Trim());
            cmd.Parameters.AddWithValue("@mobile", request.Mobile.Trim());
            cmd.Parameters.Add(new NpgsqlParameter("@dateOfBirth", NpgsqlDbType.Date) { Value = request.DateOfBirth.HasValue ? request.DateOfBirth.Value.Date : DBNull.Value });
            cmd.Parameters.AddWithValue("@drivingLicense", string.IsNullOrWhiteSpace(request.DrivingLicenseNumber) ? DBNull.Value : request.DrivingLicenseNumber.Trim().ToUpperInvariant());
            cmd.Parameters.Add(new NpgsqlParameter("@licenseExpiry", NpgsqlDbType.Date) { Value = request.LicenseExpiry.HasValue ? request.LicenseExpiry.Value.Date : DBNull.Value });
            cmd.Parameters.AddWithValue("@address", string.IsNullOrWhiteSpace(request.Address) ? DBNull.Value : request.Address.Trim());

            var affected = await cmd.ExecuteNonQueryAsync();
            return affected > 0;
        }

        public async Task<bool> UpdatePasswordHashAsync(int userId, string newPasswordHash)
        {
            const string sql = @"
                UPDATE t_user
                SET
                    c_passwordhash = @passwordHash,
                    c_updatedat = CURRENT_TIMESTAMP
                WHERE (c_userid = @userId AND c_isactive = TRUE);";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@userId", userId);
            cmd.Parameters.AddWithValue("@passwordHash", newPasswordHash);

            var affected = await cmd.ExecuteNonQueryAsync();
            return affected > 0;
        }

        public async Task<bool> UpdateProfilePhotoAsync(int userId, string fileName)
        {
            const string sql = @"
                UPDATE t_user
                SET
                    c_profileimage = @profileImage,
                    c_updatedat = CURRENT_TIMESTAMP
                WHERE (c_userid = @userId AND c_isactive = TRUE);";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@userId", userId);
            cmd.Parameters.AddWithValue("@profileImage", fileName);

            var affected = await cmd.ExecuteNonQueryAsync();
            return affected > 0;
        }

        public async Task<int> IncrementFailedLoginAsync(int userId, int maxAttempts, int lockoutMinutes)
        {
            const string sql = @"
                UPDATE t_user
                SET
                    c_failedloginattempts = c_failedloginattempts + 1,
                    c_lockoutend = CASE
                        WHEN ((c_failedloginattempts + 1) >= @maxAttempts) THEN CURRENT_TIMESTAMP + make_interval(mins => @lockoutMinutes)
                        ELSE c_lockoutend
                    END,
                    c_updatedat = CURRENT_TIMESTAMP
                WHERE (c_userid = @userId)
                RETURNING c_failedloginattempts;";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@userId", userId);
            cmd.Parameters.AddWithValue("@maxAttempts", maxAttempts);
            cmd.Parameters.AddWithValue("@lockoutMinutes", lockoutMinutes);

            var scalar = await cmd.ExecuteScalarAsync();
            return Convert.ToInt32(scalar);
        }

        public async Task ResetFailedLoginAsync(int userId)
        {
            const string sql = @"
                UPDATE t_user
                SET
                    c_failedloginattempts = 0,
                    c_lockoutend = NULL,
                    c_updatedat = CURRENT_TIMESTAMP
                WHERE (c_userid = @userId);";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@userId", userId);
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task SaveRefreshTokenAsync(RefreshToken refreshToken)
        {
            const string sql = @"
                INSERT INTO t_refreshtoken
                (
                    c_userid,
                    c_tokenhash,
                    c_expiresat,
                    c_createdat,
                    c_createdbyip
                )
                VALUES
                (
                    @userId,
                    @tokenHash,
                    @expiresAt,
                    CURRENT_TIMESTAMP,
                    @createdByIp
                );";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@userId", refreshToken.CUserId);
            cmd.Parameters.AddWithValue("@tokenHash", refreshToken.CTokenHash);
            cmd.Parameters.AddWithValue("@expiresAt", refreshToken.CExpiresAt);
            cmd.Parameters.AddWithValue("@createdByIp", (object?)refreshToken.CCreatedByIp ?? DBNull.Value);

            await cmd.ExecuteNonQueryAsync();
        }

        public async Task<RefreshToken?> GetRefreshTokenByHashAsync(string tokenHash)
        {
            const string sql = @"
                SELECT
                    rt.c_refreshtokenid,
                    rt.c_userid,
                    rt.c_tokenhash,
                    rt.c_expiresat,
                    rt.c_createdat,
                    rt.c_revokedat,
                    rt.c_replacedbytokenhash,
                    rt.c_createdbyip
                FROM t_refreshtoken AS rt
                WHERE (rt.c_tokenhash = @tokenHash)
                LIMIT 1;";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@tokenHash", tokenHash);

            await using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return new RefreshToken
                {
                    CRefreshTokenId = reader.GetInt32(0),
                    CUserId = reader.GetInt32(1),
                    CTokenHash = reader.GetString(2),
                    CExpiresAt = reader.GetFieldValue<DateTime>(3),
                    CCreatedAt = reader.GetFieldValue<DateTime>(4),
                    CRevokedAt = reader.IsDBNull(5) ? null : reader.GetFieldValue<DateTime>(5),
                    CReplacedByTokenHash = reader.IsDBNull(6) ? null : reader.GetString(6),
                    CCreatedByIp = reader.IsDBNull(7) ? null : reader.GetString(7)
                };
            }

            return null;
        }

        public async Task RotateRefreshTokenAsync(int oldTokenId, string replacedByHash, RefreshToken newToken)
        {
            const string revokeSql = @"
                UPDATE t_refreshtoken
                SET
                    c_revokedat = CURRENT_TIMESTAMP,
                    c_replacedbytokenhash = @replacedByHash
                WHERE (c_refreshtokenid = @oldTokenId);";

            const string insertSql = @"
                INSERT INTO t_refreshtoken
                (
                    c_userid,
                    c_tokenhash,
                    c_expiresat,
                    c_createdat,
                    c_createdbyip
                )
                VALUES
                (
                    @userId,
                    @tokenHash,
                    @expiresAt,
                    CURRENT_TIMESTAMP,
                    @createdByIp
                );";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var tx = await conn.BeginTransactionAsync();

            try
            {
                await using (var revokeCmd = new NpgsqlCommand(revokeSql, conn, tx))
                {
                    revokeCmd.Parameters.AddWithValue("@oldTokenId", oldTokenId);
                    revokeCmd.Parameters.AddWithValue("@replacedByHash", replacedByHash);
                    await revokeCmd.ExecuteNonQueryAsync();
                }

                await using (var insertCmd = new NpgsqlCommand(insertSql, conn, tx))
                {
                    insertCmd.Parameters.AddWithValue("@userId", newToken.CUserId);
                    insertCmd.Parameters.AddWithValue("@tokenHash", newToken.CTokenHash);
                    insertCmd.Parameters.AddWithValue("@expiresAt", newToken.CExpiresAt);
                    insertCmd.Parameters.AddWithValue("@createdByIp", (object?)newToken.CCreatedByIp ?? DBNull.Value);
                    await insertCmd.ExecuteNonQueryAsync();
                }

                await tx.CommitAsync();
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public async Task RevokeAllUserRefreshTokensAsync(int userId)
        {
            const string sql = @"
                UPDATE t_refreshtoken
                SET c_revokedat = CURRENT_TIMESTAMP
                WHERE (c_userid = @userId AND c_revokedat IS NULL);";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@userId", userId);
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task RevokeRefreshTokenAsync(string tokenHash)
        {
            const string sql = @"
                UPDATE t_refreshtoken
                SET c_revokedat = CURRENT_TIMESTAMP
                WHERE (c_tokenhash = @tokenHash AND c_revokedat IS NULL);";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@tokenHash", tokenHash);
            await cmd.ExecuteNonQueryAsync();
        }

        private static User MapUser(NpgsqlDataReader reader)
        {
            return new User
            {
                CUserId = reader.GetInt32(0),
                CFullName = reader.GetString(1),
                CEmail = reader.GetString(2),
                CPasswordHash = reader.GetString(3),
                CMobile = reader.GetString(4),
                CRole = reader.GetString(5),
                CDateOfBirth = reader.IsDBNull(6) ? null : reader.GetFieldValue<DateTime>(6),
                CDrivingLicenseNumber = reader.IsDBNull(7) ? null : reader.GetString(7),
                CLicenseExpiry = reader.IsDBNull(8) ? null : reader.GetFieldValue<DateTime>(8),
                CAddress = reader.IsDBNull(9) ? null : reader.GetString(9),
                CProfileImage = reader.IsDBNull(10) ? null : reader.GetString(10),
                CFailedLoginAttempts = reader.GetInt32(11),
                CLockoutEnd = reader.IsDBNull(12) ? null : reader.GetFieldValue<DateTime>(12),
                CIsActive = reader.GetBoolean(13),
                CCreatedAt = reader.GetFieldValue<DateTime>(14),
                CUpdatedAt = reader.GetFieldValue<DateTime>(15)
            };
        }

        #endregion
    }
}
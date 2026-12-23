using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Npgsql;
using Repositories.Interfaces;
using Repositories.Models;

namespace Repositories.Implementations
{
    public class ReviewRepository : IReviewRepository
    {
        #region Variable Declaration

        private readonly string _connectionString;

        #endregion

        #region Common

        public ReviewRepository(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") ?? string.Empty;
        }

        #endregion

        #region Functions

        public async Task<List<Review>> GetByVehicleIdAsync(int vehicleId)
        {
            const string sql = @"
                SELECT
                    r.c_reviewid,
                    r.c_bookingid,
                    r.c_userid,
                    r.c_vehicleid,
                    r.c_rating,
                    r.c_comment,
                    r.c_createdat,
                    u.c_fullname,
                    u.c_profileimage,
                    (v.c_brand || ' ' || v.c_modelname) AS c_vehicletitle
                FROM t_review AS r
                INNER JOIN t_user AS u
                    ON r.c_userid = u.c_userid
                INNER JOIN t_vehicle AS v
                    ON r.c_vehicleid = v.c_vehicleid
                WHERE (r.c_vehicleid = @vehicleId)
                ORDER BY r.c_createdat DESC, r.c_reviewid DESC;";

            var list = new List<Review>();
            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@vehicleId", vehicleId);

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(MapReview(reader));
            }

            return list;
        }

        public async Task<List<Review>> GetRecentTestimonialsAsync(int limit = 6)
        {
            var safeLimit = limit < 1 ? 3 : (limit > 12 ? 12 : limit);

            const string sql = @"
                SELECT
                    r.c_reviewid,
                    r.c_bookingid,
                    r.c_userid,
                    r.c_vehicleid,
                    r.c_rating,
                    r.c_comment,
                    r.c_createdat,
                    u.c_fullname,
                    u.c_profileimage,
                    (v.c_brand || ' ' || v.c_modelname) AS c_vehicletitle
                FROM t_review AS r
                INNER JOIN t_user AS u
                    ON r.c_userid = u.c_userid
                INNER JOIN t_vehicle AS v
                    ON r.c_vehicleid = v.c_vehicleid
                WHERE (r.c_rating >= 4)
                ORDER BY r.c_createdat DESC, r.c_reviewid DESC
                LIMIT @limit;";

            var list = new List<Review>();
            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@limit", safeLimit);

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(MapReview(reader));
            }

            return list;
        }

        public async Task<bool> ExistsForBookingAsync(int bookingId)
        {
            const string sql = @"
                SELECT COUNT(r.c_reviewid)
                FROM t_review AS r
                WHERE (r.c_bookingid = @bookingId);";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@bookingId", bookingId);

            var scalar = await cmd.ExecuteScalarAsync();
            return Convert.ToInt32(scalar) > 0;
        }

        public async Task<int> CreateAsync(Review review)
        {
            const string sql = @"
                INSERT INTO t_review
                (
                    c_bookingid,
                    c_userid,
                    c_vehicleid,
                    c_rating,
                    c_comment,
                    c_createdat
                )
                VALUES
                (
                    @bookingId,
                    @userId,
                    @vehicleId,
                    @rating,
                    @comment,
                    CURRENT_TIMESTAMP
                )
                RETURNING c_reviewid;";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@bookingId", review.CBookingId);
            cmd.Parameters.AddWithValue("@userId", review.CUserId);
            cmd.Parameters.AddWithValue("@vehicleId", review.CVehicleId);
            cmd.Parameters.AddWithValue("@rating", Math.Clamp(review.CRating, 1, 5));
            cmd.Parameters.AddWithValue("@comment", review.CComment.Trim());

            try
            {
                var scalar = await cmd.ExecuteScalarAsync();
                return Convert.ToInt32(scalar);
            }
            catch (PostgresException pgEx) when (pgEx.SqlState == "23505")
            {
                throw new BusinessRuleException(MessageConstants.ReviewAlreadySubmitted, 409);
            }
        }

        private static Review MapReview(NpgsqlDataReader reader)
        {
            return new Review
            {
                CReviewId = reader.GetInt32(0),
                CBookingId = reader.GetInt32(1),
                CUserId = reader.GetInt32(2),
                CVehicleId = reader.GetInt32(3),
                CRating = reader.GetInt32(4),
                CComment = reader.GetString(5),
                CCreatedAt = reader.GetFieldValue<DateTime>(6),
                CustomerName = reader.GetString(7),
                CustomerProfileImage = reader.IsDBNull(8) ? null : reader.GetString(8),
                VehicleTitle = reader.GetString(9)
            };
        }

        #endregion
    }
}
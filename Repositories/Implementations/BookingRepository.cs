using System;
using System.Collections.Generic;
using System.Data;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Npgsql;
using NpgsqlTypes;
using Repositories.Interfaces;
using Repositories.Models;

namespace Repositories.Implementations
{
    public class BookingRepository : IBookingRepository
    {
        #region Variable Declaration

        private const string BookingJoinedSelectSql = @"
                SELECT
                    b.c_bookingid,
                    b.c_bookingreference,
                    b.c_userid,
                    b.c_vehicleid,
                    b.c_pickuplocationid,
                    b.c_returnlocationid,
                    b.c_promotionid,
                    b.c_rentaltype,
                    b.c_pickuptimestamp,
                    b.c_returntimestamp,
                    b.c_blockend,
                    b.c_actualreturntimestamp,
                    b.c_baserate,
                    b.c_extrasamount,
                    b.c_discountamount,
                    b.c_gstamount,
                    b.c_depositamount,
                    b.c_totalamount,
                    b.c_cancellationfee,
                    b.c_refundamount,
                    b.c_extrasjson::TEXT,
                    b.c_status,
                    b.c_cancellationreason,
                    b.c_createdat,
                    b.c_updatedat,
                    u.c_fullname,
                    u.c_email,
                    u.c_mobile,
                    v.c_brand,
                    v.c_modelname,
                    v.c_registrationnumber,
                    v.c_primaryimage,
                    c.c_categoryname,
                    pl.c_locationname AS c_pickuplocationname,
                    rl.c_locationname AS c_returnlocationname,
                    EXISTS (SELECT 1 FROM t_review AS rv WHERE rv.c_bookingid = b.c_bookingid) AS c_hasreview
                FROM t_booking AS b
                INNER JOIN t_user AS u
                    ON b.c_userid = u.c_userid
                INNER JOIN t_vehicle AS v
                    ON b.c_vehicleid = v.c_vehicleid
                INNER JOIN t_category AS c
                    ON v.c_categoryid = c.c_categoryid
                INNER JOIN t_location AS pl
                    ON b.c_pickuplocationid = pl.c_locationid
                INNER JOIN t_location AS rl
                    ON b.c_returnlocationid = rl.c_locationid";

        private readonly string _connectionString;

        #endregion

        #region Common

        public BookingRepository(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") ?? string.Empty;
        }

        #endregion

        #region Functions

        public async Task<bool> IsVehicleAvailableAsync(
            int vehicleId,
            DateTime pickupUtc,
            DateTime blockEndUtc,
            int? excludeBookingId = null)
        {
            const string sql = @"
                SELECT COUNT(b.c_bookingid)
                FROM t_booking AS b
                WHERE (b.c_vehicleid = @vehicleId)
                  AND (b.c_status IN ('Pending', 'Confirmed', 'Active'))
                  AND (@excludeId IS NULL OR b.c_bookingid <> @excludeId)
                  AND (tstzrange(b.c_pickuptimestamp, b.c_blockend, '[)') && tstzrange(@pickupUtc, @blockEndUtc, '[)'));";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);

            var safePickup = pickupUtc.Kind == DateTimeKind.Utc ? pickupUtc : pickupUtc.ToUniversalTime();
            var safeBlockEnd = blockEndUtc.Kind == DateTimeKind.Utc ? blockEndUtc : blockEndUtc.ToUniversalTime();

            cmd.Parameters.AddWithValue("@vehicleId", vehicleId);
            cmd.Parameters.Add(new NpgsqlParameter("@excludeId", NpgsqlDbType.Integer) { Value = (object?)excludeBookingId ?? DBNull.Value });
            cmd.Parameters.Add(new NpgsqlParameter("@pickupUtc", NpgsqlDbType.TimestampTz) { Value = safePickup });
            cmd.Parameters.Add(new NpgsqlParameter("@blockEndUtc", NpgsqlDbType.TimestampTz) { Value = safeBlockEnd });

            var scalar = await cmd.ExecuteScalarAsync();
            return Convert.ToInt32(scalar) == 0;
        }

        public async Task<List<int>> GetUnavailableVehicleIdsAsync(
            DateTime pickupUtc,
            DateTime returnUtc,
            int bufferMinutes)
        {
            const string sql = @"
                SELECT DISTINCT b.c_vehicleid
                FROM t_booking AS b
                WHERE (b.c_status IN ('Pending', 'Confirmed', 'Active'))
                  AND (tstzrange(b.c_pickuptimestamp, b.c_blockend, '[)') && tstzrange(@pickupUtc, @blockEndUtc, '[)'));";

            var ids = new List<int>();
            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);

            var safePickup = pickupUtc.Kind == DateTimeKind.Utc ? pickupUtc : pickupUtc.ToUniversalTime();
            var safeReturn = returnUtc.Kind == DateTimeKind.Utc ? returnUtc : returnUtc.ToUniversalTime();
            var safeBlockEnd = safeReturn.AddMinutes(bufferMinutes < 0 ? 60 : bufferMinutes);

            cmd.Parameters.Add(new NpgsqlParameter("@pickupUtc", NpgsqlDbType.TimestampTz) { Value = safePickup });
            cmd.Parameters.Add(new NpgsqlParameter("@blockEndUtc", NpgsqlDbType.TimestampTz) { Value = safeBlockEnd });

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                ids.Add(reader.GetInt32(0));
            }

            return ids;
        }

        public async Task<Booking> CreateBookingAsync(int userId, BookingCreateRequest request)
        {
            const string sql = @"
                CALL spr_booking_create(
                    @p_userid,
                    @p_vehicleid,
                    @p_pickuplocationid,
                    @p_returnlocationid,
                    @p_rentaltype,
                    @p_pickuptimestamp,
                    @p_returntimestamp,
                    @p_promocode,
                    @p_extrasamount,
                    @p_extrasjson,
                    @p_bookingid,
                    @p_bookingreference,
                    @p_blockend
                );";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var tx = await conn.BeginTransactionAsync();

            try
            {
                await using var cmd = new NpgsqlCommand(sql, conn, tx);

                var safePickup = request.PickupTimestamp.Kind == DateTimeKind.Utc
                    ? request.PickupTimestamp
                    : request.PickupTimestamp.ToUniversalTime();
                var safeReturn = request.ReturnTimestamp.Kind == DateTimeKind.Utc
                    ? request.ReturnTimestamp
                    : request.ReturnTimestamp.ToUniversalTime();

                cmd.Parameters.AddWithValue("@p_userid", userId);
                cmd.Parameters.AddWithValue("@p_vehicleid", request.VehicleId);
                cmd.Parameters.AddWithValue("@p_pickuplocationid", request.PickupLocationId);
                cmd.Parameters.AddWithValue("@p_returnlocationid", request.ReturnLocationId);
                cmd.Parameters.AddWithValue("@p_rentaltype", string.IsNullOrWhiteSpace(request.RentalType) ? "Daily" : request.RentalType.Trim());
                cmd.Parameters.Add(new NpgsqlParameter("@p_pickuptimestamp", NpgsqlDbType.TimestampTz) { Value = safePickup });
                cmd.Parameters.Add(new NpgsqlParameter("@p_returntimestamp", NpgsqlDbType.TimestampTz) { Value = safeReturn });
                cmd.Parameters.Add(new NpgsqlParameter("@p_promocode", NpgsqlDbType.Varchar)
                {
                    Value = string.IsNullOrWhiteSpace(request.PromoCode) ? DBNull.Value : request.PromoCode.Trim().ToUpperInvariant()
                });
                cmd.Parameters.AddWithValue("@p_extrasamount", request.ExtrasAmount < 0m ? 0m : request.ExtrasAmount);
                cmd.Parameters.Add(new NpgsqlParameter("@p_extrasjson", NpgsqlDbType.Jsonb)
                {
                    Value = string.IsNullOrWhiteSpace(request.ExtrasJson) ? "[]" : request.ExtrasJson
                });

                var outBookingId = new NpgsqlParameter("@p_bookingid", NpgsqlDbType.Integer)
                {
                    Direction = ParameterDirection.InputOutput,
                    Value = DBNull.Value
                };
                var outBookingRef = new NpgsqlParameter("@p_bookingreference", NpgsqlDbType.Varchar, 30)
                {
                    Direction = ParameterDirection.InputOutput,
                    Value = DBNull.Value
                };
                var outBlockEnd = new NpgsqlParameter("@p_blockend", NpgsqlDbType.TimestampTz)
                {
                    Direction = ParameterDirection.InputOutput,
                    Value = DBNull.Value
                };

                cmd.Parameters.Add(outBookingId);
                cmd.Parameters.Add(outBookingRef);
                cmd.Parameters.Add(outBlockEnd);

                await cmd.ExecuteNonQueryAsync();
                await tx.CommitAsync();

                var createdId = Convert.ToInt32(outBookingId.Value);
                var created = await GetByIdAsync(createdId, userId);
                if (created == null)
                {
                    throw new NotFoundException(MessageConstants.BookingNotFound);
                }

                return created;
            }
            catch (PostgresException pgEx) when (pgEx.SqlState == "23P01" || pgEx.SqlState == "P0001")
            {
                await tx.RollbackAsync();
                throw new BusinessRuleException(MessageConstants.BookingSlotUnavailable, 409);
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public async Task<Booking?> GetByIdAsync(int bookingId, int? userIdFilter = null)
        {
            var sql = BookingJoinedSelectSql + @"
                WHERE (b.c_bookingid = @bookingId)
                  AND (@userIdFilter IS NULL OR b.c_userid = @userIdFilter)
                LIMIT 1;";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@bookingId", bookingId);
            cmd.Parameters.Add(new NpgsqlParameter("@userIdFilter", NpgsqlDbType.Integer) { Value = (object?)userIdFilter ?? DBNull.Value });

            await using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return MapBooking(reader);
            }

            return null;
        }

        public async Task<PagedResult<Booking>> GetUserBookingsPagedAsync(
            int userId,
            int page,
            int pageSize,
            string? statusFilter)
        {
            var safePage = page < 1 ? 1 : page;
            var safeSize = pageSize < 1 ? 10 : (pageSize > 100 ? 100 : pageSize);
            var offset = (safePage - 1) * safeSize;
            var cleanStatus = string.IsNullOrWhiteSpace(statusFilter) ? null : statusFilter.Trim();

            const string countSql = @"
                SELECT COUNT(b.c_bookingid)
                FROM t_booking AS b
                WHERE (b.c_userid = @userId)
                  AND (@statusFilter IS NULL OR b.c_status = @statusFilter);";

            var dataSql = BookingJoinedSelectSql + @"
                WHERE (b.c_userid = @userId)
                  AND (@statusFilter IS NULL OR b.c_status = @statusFilter)
                ORDER BY b.c_pickuptimestamp DESC, b.c_bookingid DESC
                LIMIT @limit OFFSET @offset;";

            var items = new List<Booking>();
            var total = 0;

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();

            await using (var countCmd = new NpgsqlCommand(countSql, conn))
            {
                countCmd.Parameters.AddWithValue("@userId", userId);
                countCmd.Parameters.Add(new NpgsqlParameter("@statusFilter", NpgsqlDbType.Varchar) { Value = (object?)cleanStatus ?? DBNull.Value });
                var scalar = await countCmd.ExecuteScalarAsync();
                total = Convert.ToInt32(scalar);
            }

            await using (var dataCmd = new NpgsqlCommand(dataSql, conn))
            {
                dataCmd.Parameters.AddWithValue("@userId", userId);
                dataCmd.Parameters.Add(new NpgsqlParameter("@statusFilter", NpgsqlDbType.Varchar) { Value = (object?)cleanStatus ?? DBNull.Value });
                dataCmd.Parameters.AddWithValue("@limit", safeSize);
                dataCmd.Parameters.AddWithValue("@offset", offset);

                await using var reader = await dataCmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    items.Add(MapBooking(reader));
                }
            }

            return new PagedResult<Booking>(items, total, safePage, safeSize);
        }

        public async Task<PagedResult<Booking>> GetAdminBookingsPagedAsync(
            int page,
            int pageSize,
            string? search,
            string? statusFilter,
            int? locationId,
            string? sortField,
            string? sortDir)
        {
            var safePage = page < 1 ? 1 : page;
            var safeSize = pageSize < 1 ? 10 : (pageSize > 100 ? 100 : pageSize);
            var offset = (safePage - 1) * safeSize;
            var cleanSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
            var cleanStatus = string.IsNullOrWhiteSpace(statusFilter) ? null : statusFilter.Trim();
            var orderCol = ResolveSafeSortColumn(sortField);
            var orderDir = string.Equals(sortDir, "asc", StringComparison.OrdinalIgnoreCase) ? "ASC" : "DESC";

            const string countSql = @"
                SELECT COUNT(b.c_bookingid)
                FROM t_booking AS b
                INNER JOIN t_user AS u
                    ON b.c_userid = u.c_userid
                INNER JOIN t_vehicle AS v
                    ON b.c_vehicleid = v.c_vehicleid
                WHERE (@statusFilter IS NULL OR b.c_status = @statusFilter)
                  AND (@locationId IS NULL OR b.c_pickuplocationid = @locationId)
                  AND
                  (
                      @search IS NULL
                      OR b.c_bookingreference ILIKE @searchPattern
                      OR u.c_fullname ILIKE @searchPattern
                      OR u.c_email ILIKE @searchPattern
                      OR v.c_registrationnumber ILIKE @searchPattern
                      OR v.c_modelname ILIKE @searchPattern
                  );";

            var dataSql = BookingJoinedSelectSql + $@"
                WHERE (@statusFilter IS NULL OR b.c_status = @statusFilter)
                  AND (@locationId IS NULL OR b.c_pickuplocationid = @locationId)
                  AND
                  (
                      @search IS NULL
                      OR b.c_bookingreference ILIKE @searchPattern
                      OR u.c_fullname ILIKE @searchPattern
                      OR u.c_email ILIKE @searchPattern
                      OR v.c_registrationnumber ILIKE @searchPattern
                      OR v.c_modelname ILIKE @searchPattern
                  )
                ORDER BY {orderCol} {orderDir}, b.c_bookingid DESC
                LIMIT @limit OFFSET @offset;";

            var items = new List<Booking>();
            var total = 0;

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();

            await using (var countCmd = new NpgsqlCommand(countSql, conn))
            {
                countCmd.Parameters.Add(new NpgsqlParameter("@statusFilter", NpgsqlDbType.Varchar) { Value = (object?)cleanStatus ?? DBNull.Value });
                countCmd.Parameters.Add(new NpgsqlParameter("@locationId", NpgsqlDbType.Integer) { Value = (object?)locationId ?? DBNull.Value });
                countCmd.Parameters.Add(new NpgsqlParameter("@search", NpgsqlDbType.Varchar) { Value = (object?)cleanSearch ?? DBNull.Value });
                countCmd.Parameters.Add(new NpgsqlParameter("@searchPattern", NpgsqlDbType.Varchar) { Value = cleanSearch == null ? DBNull.Value : $"%{cleanSearch}%" });
                var scalar = await countCmd.ExecuteScalarAsync();
                total = Convert.ToInt32(scalar);
            }

            await using (var dataCmd = new NpgsqlCommand(dataSql, conn))
            {
                dataCmd.Parameters.Add(new NpgsqlParameter("@statusFilter", NpgsqlDbType.Varchar) { Value = (object?)cleanStatus ?? DBNull.Value });
                dataCmd.Parameters.Add(new NpgsqlParameter("@locationId", NpgsqlDbType.Integer) { Value = (object?)locationId ?? DBNull.Value });
                dataCmd.Parameters.Add(new NpgsqlParameter("@search", NpgsqlDbType.Varchar) { Value = (object?)cleanSearch ?? DBNull.Value });
                dataCmd.Parameters.Add(new NpgsqlParameter("@searchPattern", NpgsqlDbType.Varchar) { Value = cleanSearch == null ? DBNull.Value : $"%{cleanSearch}%" });
                dataCmd.Parameters.AddWithValue("@limit", safeSize);
                dataCmd.Parameters.AddWithValue("@offset", offset);

                await using var reader = await dataCmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    items.Add(MapBooking(reader));
                }
            }

            return new PagedResult<Booking>(items, total, safePage, safeSize);
        }

        public async Task<(decimal CancellationFee, decimal RefundAmount)> CancelBookingAsync(
            int bookingId,
            int userId,
            string reason)
        {
            const string sql = @"
                CALL spr_booking_cancel(
                    @p_bookingid,
                    @p_userid,
                    @p_cancellationreason,
                    @p_cancellationfee,
                    @p_refundamount
                );";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var tx = await conn.BeginTransactionAsync();

            try
            {
                await using var cmd = new NpgsqlCommand(sql, conn, tx);
                cmd.Parameters.AddWithValue("@p_bookingid", bookingId);
                cmd.Parameters.AddWithValue("@p_userid", userId);
                cmd.Parameters.AddWithValue("@p_cancellationreason", reason.Trim());

                var outFee = new NpgsqlParameter("@p_cancellationfee", NpgsqlDbType.Numeric)
                {
                    Direction = ParameterDirection.InputOutput,
                    Value = 0.00m
                };
                var outRefund = new NpgsqlParameter("@p_refundamount", NpgsqlDbType.Numeric)
                {
                    Direction = ParameterDirection.InputOutput,
                    Value = 0.00m
                };

                cmd.Parameters.Add(outFee);
                cmd.Parameters.Add(outRefund);

                await cmd.ExecuteNonQueryAsync();
                await tx.CommitAsync();

                var fee = Convert.ToDecimal(outFee.Value);
                var refund = Convert.ToDecimal(outRefund.Value);
                return (fee, refund);
            }
            catch (PostgresException pgEx) when (pgEx.SqlState == "P0001")
            {
                await tx.RollbackAsync();
                throw new BusinessRuleException(MessageConstants.BookingCannotCancelStatus, 400);
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public async Task<Booking> ExtendBookingAsync(
            int bookingId,
            int userId,
            DateTime newReturnUtc,
            DateTime newBlockEndUtc,
            PriceQuoteResult newQuote,
            string idempotencyKey,
            string gateway,
            string paymentMethodDetail,
            string gatewayToken)
        {
            const string updateBookingSql = @"
                UPDATE t_booking
                SET
                    c_returntimestamp = @newReturnUtc,
                    c_blockend = @newBlockEndUtc,
                    c_baserate = @newBaseRate,
                    c_discountamount = @newDiscountAmount,
                    c_gstamount = @newGstAmount,
                    c_depositamount = @newDepositAmount,
                    c_totalamount = @newTotalAmount,
                    c_status = CASE WHEN (c_status = 'Pending') THEN 'Confirmed' ELSE c_status END,
                    c_updatedat = CURRENT_TIMESTAMP
                WHERE (c_bookingid = @bookingId AND c_userid = @userId AND c_status IN ('Pending', 'Confirmed', 'Active'));";

            const string updatePaymentSql = @"
                UPDATE t_payment
                SET
                    c_idempotencykey = @idempotencyKey,
                    c_gateway = @gateway,
                    c_paymentmethoddetail = @paymentMethodDetail,
                    c_gatewaytoken = @gatewayToken,
                    c_amount = @amount,
                    c_cgstamount = @cgstAmount,
                    c_sgstamount = @sgstAmount,
                    c_status = 'Completed',
                    c_paidat = CURRENT_TIMESTAMP
                WHERE (c_bookingid = @bookingId);";

            const string insertPaymentSql = @"
                INSERT INTO t_payment
                (
                    c_bookingid,
                    c_idempotencykey,
                    c_invoicenumber,
                    c_gateway,
                    c_paymentmethoddetail,
                    c_gatewaytoken,
                    c_amount,
                    c_cgstamount,
                    c_sgstamount,
                    c_status,
                    c_paidat
                )
                VALUES
                (
                    @bookingId,
                    @idempotencyKey,
                    @invoiceNumber,
                    @gateway,
                    @paymentMethodDetail,
                    @gatewayToken,
                    @amount,
                    @cgstAmount,
                    @sgstAmount,
                    'Completed',
                    CURRENT_TIMESTAMP
                );";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var tx = await conn.BeginTransactionAsync();

            try
            {
                var safeReturn = newReturnUtc.Kind == DateTimeKind.Utc ? newReturnUtc : newReturnUtc.ToUniversalTime();
                var safeBlockEnd = newBlockEndUtc.Kind == DateTimeKind.Utc ? newBlockEndUtc : newBlockEndUtc.ToUniversalTime();

                await using (var cmd = new NpgsqlCommand(updateBookingSql, conn, tx))
                {
                    cmd.Parameters.AddWithValue("@bookingId", bookingId);
                    cmd.Parameters.AddWithValue("@userId", userId);
                    cmd.Parameters.Add(new NpgsqlParameter("@newReturnUtc", NpgsqlDbType.TimestampTz) { Value = safeReturn });
                    cmd.Parameters.Add(new NpgsqlParameter("@newBlockEndUtc", NpgsqlDbType.TimestampTz) { Value = safeBlockEnd });
                    cmd.Parameters.AddWithValue("@newBaseRate", Math.Max(0m, newQuote.CAdjustedBaseRate));
                    cmd.Parameters.AddWithValue("@newDiscountAmount", Math.Max(0m, newQuote.CDiscountAmount));
                    cmd.Parameters.AddWithValue("@newGstAmount", Math.Max(0m, newQuote.CGstAmount));
                    cmd.Parameters.AddWithValue("@newDepositAmount", Math.Max(0m, newQuote.CDepositAmount));
                    cmd.Parameters.AddWithValue("@newTotalAmount", Math.Max(0m, newQuote.CTotalAmount));

                    var affected = await cmd.ExecuteNonQueryAsync();
                    if (affected == 0)
                    {
                        await tx.RollbackAsync();
                        throw new NotFoundException(MessageConstants.BookingNotFound);
                    }
                }

                var safeIdemp = string.IsNullOrWhiteSpace(idempotencyKey)
                    ? $"IDEMP-EXT-{bookingId}-{DateTime.UtcNow.Ticks}"
                    : idempotencyKey.Trim();
                var cgst = Math.Round(newQuote.CGstAmount / 2.0m, 2);
                var sgst = Math.Max(0m, newQuote.CGstAmount - cgst);

                int paymentUpdated;
                await using (var payUpdateCmd = new NpgsqlCommand(updatePaymentSql, conn, tx))
                {
                    payUpdateCmd.Parameters.AddWithValue("@bookingId", bookingId);
                    payUpdateCmd.Parameters.AddWithValue("@idempotencyKey", safeIdemp);
                    payUpdateCmd.Parameters.AddWithValue("@gateway", gateway);
                    payUpdateCmd.Parameters.AddWithValue("@paymentMethodDetail", paymentMethodDetail);
                    payUpdateCmd.Parameters.AddWithValue("@gatewayToken", gatewayToken);
                    payUpdateCmd.Parameters.AddWithValue("@amount", Math.Max(0m, newQuote.CTotalAmount));
                    payUpdateCmd.Parameters.AddWithValue("@cgstAmount", cgst);
                    payUpdateCmd.Parameters.AddWithValue("@sgstAmount", sgst);

                    paymentUpdated = await payUpdateCmd.ExecuteNonQueryAsync();
                }

                if (paymentUpdated == 0)
                {
                    var invoiceNumber = $"INV-RN-{DateTime.UtcNow:yyyyMM}-{bookingId:D5}";
                    await using var payInsertCmd = new NpgsqlCommand(insertPaymentSql, conn, tx);
                    payInsertCmd.Parameters.AddWithValue("@bookingId", bookingId);
                    payInsertCmd.Parameters.AddWithValue("@idempotencyKey", safeIdemp);
                    payInsertCmd.Parameters.AddWithValue("@invoiceNumber", invoiceNumber);
                    payInsertCmd.Parameters.AddWithValue("@gateway", gateway);
                    payInsertCmd.Parameters.AddWithValue("@paymentMethodDetail", paymentMethodDetail);
                    payInsertCmd.Parameters.AddWithValue("@gatewayToken", gatewayToken);
                    payInsertCmd.Parameters.AddWithValue("@amount", Math.Max(0m, newQuote.CTotalAmount));
                    payInsertCmd.Parameters.AddWithValue("@cgstAmount", cgst);
                    payInsertCmd.Parameters.AddWithValue("@sgstAmount", sgst);

                    await payInsertCmd.ExecuteNonQueryAsync();
                }

                await tx.CommitAsync();

                var updated = await GetByIdAsync(bookingId, userId);
                if (updated == null)
                {
                    throw new NotFoundException(MessageConstants.BookingNotFound);
                }

                return updated;
            }
            catch (PostgresException pgEx) when (pgEx.SqlState == "23P01")
            {
                await tx.RollbackAsync();
                throw new BusinessRuleException(MessageConstants.BookingSlotUnavailable, 409);
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public async Task<bool> UpdateStatusAsync(int bookingId, string newStatus)
        {
            const string sql = @"
                UPDATE t_booking
                SET
                    c_status = @newStatus,
                    c_actualreturntimestamp = CASE WHEN (@newStatus = 'Completed') THEN CURRENT_TIMESTAMP ELSE c_actualreturntimestamp END,
                    c_updatedat = CURRENT_TIMESTAMP
                WHERE (c_bookingid = @bookingId);";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@bookingId", bookingId);
            cmd.Parameters.AddWithValue("@newStatus", newStatus.Trim());

            var affected = await cmd.ExecuteNonQueryAsync();
            return affected > 0;
        }

        private static string ResolveSafeSortColumn(string? sortField)
        {
            if (string.IsNullOrWhiteSpace(sortField))
            {
                return "b.c_pickuptimestamp";
            }

            return sortField.Trim().ToLowerInvariant() switch
            {
                "cbookingreference" or "bookingreference" => "b.c_bookingreference",
                "cpickuptimestamp" or "pickuptimestamp" => "b.c_pickuptimestamp",
                "creturntimestamp" or "returntimestamp" => "b.c_returntimestamp",
                "ctotalamount" or "totalamount" => "b.c_totalamount",
                "cstatus" or "status" => "b.c_status",
                "customername" => "u.c_fullname",
                "registrationnumber" => "v.c_registrationnumber",
                _ => "b.c_pickuptimestamp"
            };
        }

        private static Booking MapBooking(NpgsqlDataReader reader)
        {
            return new Booking
            {
                CBookingId = reader.GetInt32(0),
                CBookingReference = reader.GetString(1),
                CUserId = reader.GetInt32(2),
                CVehicleId = reader.GetInt32(3),
                CPickupLocationId = reader.GetInt32(4),
                CReturnLocationId = reader.GetInt32(5),
                CPromotionId = reader.IsDBNull(6) ? null : reader.GetInt32(6),
                CRentalType = reader.GetString(7),
                CPickupTimestamp = reader.GetFieldValue<DateTime>(8),
                CReturnTimestamp = reader.GetFieldValue<DateTime>(9),
                CBlockEnd = reader.GetFieldValue<DateTime>(10),
                CActualReturnTimestamp = reader.IsDBNull(11) ? null : reader.GetFieldValue<DateTime>(11),
                CBaseRate = reader.GetDecimal(12),
                CExtrasAmount = reader.GetDecimal(13),
                CDiscountAmount = reader.GetDecimal(14),
                CGstAmount = reader.GetDecimal(15),
                CDepositAmount = reader.GetDecimal(16),
                CTotalAmount = reader.GetDecimal(17),
                CCancellationFee = reader.GetDecimal(18),
                CRefundAmount = reader.GetDecimal(19),
                CExtrasJson = reader.GetString(20),
                CStatus = reader.GetString(21),
                CCancellationReason = reader.IsDBNull(22) ? null : reader.GetString(22),
                CCreatedAt = reader.GetFieldValue<DateTime>(23),
                CUpdatedAt = reader.GetFieldValue<DateTime>(24),
                CustomerName = reader.GetString(25),
                CustomerEmail = reader.GetString(26),
                CustomerMobile = reader.GetString(27),
                VehicleBrand = reader.GetString(28),
                VehicleModelName = reader.GetString(29),
                RegistrationNumber = reader.GetString(30),
                VehicleImage = reader.IsDBNull(31) ? null : reader.GetString(31),
                CategoryName = reader.GetString(32),
                PickupLocationName = reader.GetString(33),
                ReturnLocationName = reader.GetString(34),
                HasReview = reader.GetBoolean(35)
            };
        }

        #endregion
    }
}
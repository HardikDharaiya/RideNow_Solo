using System;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Npgsql;
using NpgsqlTypes;
using Repositories.Interfaces;
using Repositories.Models;

namespace Repositories.Implementations
{
    public class PaymentRepository : IPaymentRepository
    {
        #region Variable Declaration

        private readonly string _connectionString;

        #endregion

        #region Common

        public PaymentRepository(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") ?? string.Empty;
        }

        #endregion

        #region Functions

        public async Task<Payment?> GetByIdempotencyKeyAsync(string idempotencyKey)
        {
            const string sql = @"
                SELECT
                    p.c_paymentid,
                    p.c_bookingid,
                    p.c_idempotencykey,
                    p.c_invoicenumber,
                    p.c_gateway,
                    p.c_paymentmethoddetail,
                    p.c_gatewaytoken,
                    p.c_amount,
                    p.c_cgstamount,
                    p.c_sgstamount,
                    p.c_status,
                    p.c_paidat,
                    b.c_bookingreference,
                    u.c_fullname,
                    u.c_email,
                    (v.c_brand || ' ' || v.c_modelname) AS c_vehicletitle,
                    v.c_registrationnumber,
                    pl.c_locationname AS c_pickuplocationname,
                    rl.c_locationname AS c_returnlocationname,
                    b.c_pickuptimestamp,
                    b.c_returntimestamp,
                    b.c_baserate,
                    b.c_extrasamount,
                    b.c_discountamount,
                    b.c_depositamount
                FROM t_payment AS p
                INNER JOIN t_booking AS b
                    ON p.c_bookingid = b.c_bookingid
                INNER JOIN t_user AS u
                    ON b.c_userid = u.c_userid
                INNER JOIN t_vehicle AS v
                    ON b.c_vehicleid = v.c_vehicleid
                INNER JOIN t_location AS pl
                    ON b.c_pickuplocationid = pl.c_locationid
                INNER JOIN t_location AS rl
                    ON b.c_returnlocationid = rl.c_locationid
                WHERE (p.c_idempotencykey = @idempotencyKey)
                LIMIT 1;";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@idempotencyKey", idempotencyKey.Trim());

            await using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return MapPaymentReceipt(reader);
            }

            return null;
        }

        public async Task<Payment?> GetReceiptByBookingIdAsync(int bookingId, int? userIdFilter = null)
        {
            const string sql = @"
                SELECT
                    COALESCE(p.c_paymentid, 0) AS c_paymentid,
                    b.c_bookingid,
                    COALESCE(p.c_idempotencykey, 'PENDING-CHECKOUT') AS c_idempotencykey,
                    COALESCE(p.c_invoicenumber, 'INV-' || b.c_bookingreference) AS c_invoicenumber,
                    COALESCE(p.c_gateway, 'UPI') AS c_gateway,
                    COALESCE(p.c_paymentmethoddetail, 'Pending Settlement') AS c_paymentmethoddetail,
                    COALESCE(p.c_gatewaytoken, 'TOK-PENDING') AS c_gatewaytoken,
                    COALESCE(p.c_amount, b.c_totalamount) AS c_amount,
                    COALESCE(p.c_cgstamount, ROUND(b.c_gstamount / 2.0, 2)) AS c_cgstamount,
                    COALESCE(p.c_sgstamount, b.c_gstamount - ROUND(b.c_gstamount / 2.0, 2)) AS c_sgstamount,
                    COALESCE(p.c_status, b.c_status) AS c_status,
                    COALESCE(p.c_paidat, b.c_createdat) AS c_paidat,
                    b.c_bookingreference,
                    u.c_fullname,
                    u.c_email,
                    (v.c_brand || ' ' || v.c_modelname) AS c_vehicletitle,
                    v.c_registrationnumber,
                    pl.c_locationname AS c_pickuplocationname,
                    rl.c_locationname AS c_returnlocationname,
                    b.c_pickuptimestamp,
                    b.c_returntimestamp,
                    b.c_baserate,
                    b.c_extrasamount,
                    b.c_discountamount,
                    b.c_depositamount
                FROM t_booking AS b
                INNER JOIN t_user AS u
                    ON b.c_userid = u.c_userid
                INNER JOIN t_vehicle AS v
                    ON b.c_vehicleid = v.c_vehicleid
                INNER JOIN t_location AS pl
                    ON b.c_pickuplocationid = pl.c_locationid
                INNER JOIN t_location AS rl
                    ON b.c_returnlocationid = rl.c_locationid
                LEFT JOIN t_payment AS p
                    ON b.c_bookingid = p.c_bookingid
                WHERE (b.c_bookingid = @bookingId)
                  AND (@userIdFilter IS NULL OR b.c_userid = @userIdFilter)
                ORDER BY p.c_paymentid DESC NULLS LAST
                LIMIT 1;";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@bookingId", bookingId);
            cmd.Parameters.Add(new NpgsqlParameter("@userIdFilter", NpgsqlDbType.Integer) { Value = (object?)userIdFilter ?? DBNull.Value });

            await using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return MapPaymentReceipt(reader);
            }

            return null;
        }

        public async Task<Payment> RecordPaymentAndConfirmBookingAsync(Payment payment)
        {
            const string insertSql = @"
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
                )
                RETURNING c_paymentid;";

            const string confirmBookingSql = @"
                UPDATE t_booking
                SET
                    c_status = 'Confirmed',
                    c_updatedat = CURRENT_TIMESTAMP
                WHERE (c_bookingid = @bookingId AND c_status = 'Pending');";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var tx = await conn.BeginTransactionAsync();

            try
            {
                await using (var insertCmd = new NpgsqlCommand(insertSql, conn, tx))
                {
                    insertCmd.Parameters.AddWithValue("@bookingId", payment.CBookingId);
                    insertCmd.Parameters.AddWithValue("@idempotencyKey", payment.CIdempotencyKey.Trim());
                    insertCmd.Parameters.AddWithValue("@invoiceNumber", payment.CInvoiceNumber.Trim());
                    insertCmd.Parameters.AddWithValue("@gateway", payment.CGateway.Trim());
                    insertCmd.Parameters.AddWithValue("@paymentMethodDetail", payment.CPaymentMethodDetail.Trim());
                    insertCmd.Parameters.AddWithValue("@gatewayToken", payment.CGatewayToken.Trim());
                    insertCmd.Parameters.AddWithValue("@amount", payment.CAmount);
                    insertCmd.Parameters.AddWithValue("@cgstAmount", payment.CCgstAmount);
                    insertCmd.Parameters.AddWithValue("@sgstAmount", payment.CSgstAmount);

                    await insertCmd.ExecuteScalarAsync();
                }

                await using (var updateCmd = new NpgsqlCommand(confirmBookingSql, conn, tx))
                {
                    updateCmd.Parameters.AddWithValue("@bookingId", payment.CBookingId);
                    await updateCmd.ExecuteNonQueryAsync();
                }

                await tx.CommitAsync();

                var receipt = await GetReceiptByBookingIdAsync(payment.CBookingId, null);
                if (receipt == null)
                {
                    throw new NotFoundException(MessageConstants.BookingNotFound);
                }

                return receipt;
            }
            catch (PostgresException pgEx) when (pgEx.SqlState == "23505")
            {
                await tx.RollbackAsync();
                var existing = await GetByIdempotencyKeyAsync(payment.CIdempotencyKey);
                if (existing != null)
                {
                    return existing;
                }
                throw;
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public async Task<bool> MarkRefundedAsync(int bookingId)
        {
            const string sql = @"
                UPDATE t_payment
                SET c_status = 'Refunded'
                WHERE (c_bookingid = @bookingId AND c_status = 'Completed');";

            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@bookingId", bookingId);

            var affected = await cmd.ExecuteNonQueryAsync();
            return affected > 0;
        }

        private static Payment MapPaymentReceipt(NpgsqlDataReader reader)
        {
            return new Payment
            {
                CPaymentId = reader.GetInt32(0),
                CBookingId = reader.GetInt32(1),
                CIdempotencyKey = reader.GetString(2),
                CInvoiceNumber = reader.GetString(3),
                CGateway = reader.GetString(4),
                CPaymentMethodDetail = reader.GetString(5),
                CGatewayToken = reader.GetString(6),
                CAmount = reader.GetDecimal(7),
                CCgstAmount = reader.GetDecimal(8),
                CSgstAmount = reader.GetDecimal(9),
                CStatus = reader.GetString(10),
                CPaidAt = reader.GetFieldValue<DateTime>(11),
                BookingReference = reader.GetString(12),
                CustomerName = reader.GetString(13),
                CustomerEmail = reader.GetString(14),
                VehicleTitle = reader.GetString(15),
                RegistrationNumber = reader.GetString(16),
                PickupLocationName = reader.GetString(17),
                ReturnLocationName = reader.GetString(18),
                PickupTimestamp = reader.GetFieldValue<DateTime>(19),
                ReturnTimestamp = reader.GetFieldValue<DateTime>(20),
                BaseRate = reader.GetDecimal(21),
                ExtrasAmount = reader.GetDecimal(22),
                DiscountAmount = reader.GetDecimal(23),
                DepositAmount = reader.GetDecimal(24)
            };
        }

        #endregion
    }
}
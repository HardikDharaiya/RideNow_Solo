using System;
using System.Threading.Tasks;
using Repositories.Models;

namespace Repositories.Interfaces
{
    public interface IPaymentRepository
    {
        #region Functions

        Task<Payment?> GetByIdempotencyKeyAsync(string idempotencyKey);

        Task<Payment?> GetReceiptByBookingIdAsync(int bookingId, int? userIdFilter = null);

        Task<Payment> RecordPaymentAndConfirmBookingAsync(Payment payment);

        Task<bool> MarkRefundedAsync(int bookingId);

        #endregion
    }
}
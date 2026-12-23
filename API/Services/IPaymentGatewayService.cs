using System;
using System.Threading.Tasks;
using Repositories.Models;

namespace API.Services
{
    public interface IPaymentGatewayService
    {
        #region Functions

        Task<Payment> ProcessBookingPaymentAsync(int userId, string userRole, PaymentProcessRequest request);

        Task<Payment> GetReceiptByBookingIdAsync(int bookingId, int userId, string userRole);

        Task<bool> RefundBookingPaymentAsync(int bookingId);

        bool ValidateLuhnChecksum(string cardNumber);

        string DetectCardBrand(string cardNumber);

        #endregion
    }
}
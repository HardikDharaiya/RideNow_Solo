using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Repositories.Models;

namespace Repositories.Interfaces
{
    public interface IBookingRepository
    {
        #region Functions

        Task<bool> IsVehicleAvailableAsync(int vehicleId, DateTime pickupUtc, DateTime blockEndUtc, int? excludeBookingId = null);

        Task<List<int>> GetUnavailableVehicleIdsAsync(DateTime pickupUtc, DateTime returnUtc, int bufferMinutes);

        Task<Booking> CreateBookingAsync(int userId, BookingCreateRequest request);

        Task<Booking?> GetByIdAsync(int bookingId, int? userIdFilter = null);

        Task<PagedResult<Booking>> GetUserBookingsPagedAsync(int userId, int page, int pageSize, string? statusFilter);

        Task<PagedResult<Booking>> GetAdminBookingsPagedAsync(int page, int pageSize, string? search, string? statusFilter, int? locationId, string? sortField, string? sortDir);

        Task<(decimal CancellationFee, decimal RefundAmount)> CancelBookingAsync(int bookingId, int userId, string reason);

        Task<Booking> ExtendBookingAsync(
            int bookingId,
            int userId,
            DateTime newReturnUtc,
            DateTime newBlockEndUtc,
            PriceQuoteResult newQuote,
            string idempotencyKey,
            string gateway,
            string paymentMethodDetail,
            string gatewayToken);

        Task<bool> UpdateStatusAsync(int bookingId, string newStatus);

        #endregion
    }
}
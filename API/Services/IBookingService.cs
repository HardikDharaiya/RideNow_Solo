using System;
using System.Threading.Tasks;
using Repositories.Models;

namespace API.Services
{
    public interface IBookingService
    {
        #region Functions

        Task<Booking> CreateBookingAsync(int userId, BookingCreateRequest request);

        Task<Booking> GetUserBookingByIdAsync(int bookingId, int userId, string userRole);

        Task<PagedResult<Booking>> GetUserBookingsPagedAsync(int userId, int page, int pageSize, string? statusFilter);

        Task<PagedResult<Booking>> GetAdminBookingsPagedAsync(int page, int pageSize, string? search, string? statusFilter, int? locationId, string? sortField, string? sortDir);

        Task<(decimal CancellationFee, decimal RefundAmount)> CancelBookingAsync(int bookingId, int userId, string userRole, string reason);

        Task<Booking> ExtendBookingAsync(int bookingId, int userId, BookingExtendRequest request);

        Task<bool> UpdateBookingStatusByAdminAsync(int bookingId, string newStatus);

        #endregion
    }
}
using System;
using System.Security.Claims;
using System.Threading.Tasks;
using API.Filters;
using API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Repositories.Models;

namespace API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    [ServiceFilter(typeof(AuditLogFilter))]
    public class BookingController : ControllerBase
    {
        #region Variable Declaration

        private readonly IBookingService _bookingService;
        private readonly IAvailabilityService _availabilityService;

        #endregion

        #region Common

        public BookingController(
            IBookingService bookingService,
            IAvailabilityService availabilityService)
        {
            _bookingService = bookingService;
            _availabilityService = availabilityService;
        }

        #endregion

        #region Events

        [HttpPost("hold")]
        public async Task<IActionResult> AcquireHold([FromBody] PriceQuoteRequest request)
        {
            var userId = GetClaimUserId();
            var (slotKey, expiresAtUtc) = await _availabilityService.AcquireCheckoutHoldAsync(
                userId,
                request.VehicleId,
                request.PickupTimestamp,
                request.ReturnTimestamp);

            var payload = new
            {
                vehicleId = request.VehicleId,
                slotKey = slotKey,
                expiresAtUtc = expiresAtUtc
            };

            return Ok(ApiResponse<object>.Ok(payload, MessageConstants.BookingHoldAcquired));
        }

        [HttpPost]
        public async Task<IActionResult> CreateBooking([FromBody] BookingCreateRequest request)
        {
            var userId = GetClaimUserId();
            var booking = await _bookingService.CreateBookingAsync(userId, request);
            return StatusCode(StatusCodes.Status201Created, ApiResponse<Booking>.Ok(booking, MessageConstants.BookingCreatedSuccess));
        }

        [HttpGet("my")]
        public async Task<IActionResult> GetMyBookings(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 10,
            [FromQuery] string? status = null)
        {
            var userId = GetClaimUserId();
            var paged = await _bookingService.GetUserBookingsPagedAsync(userId, page, pageSize, status);
            return Ok(ApiResponse<PagedResult<Booking>>.Ok(paged, MessageConstants.VehicleListLoaded));
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetById(int id)
        {
            var userId = GetClaimUserId();
            var role = GetClaimUserRole();
            var booking = await _bookingService.GetUserBookingByIdAsync(id, userId, role);
            return Ok(ApiResponse<Booking>.Ok(booking, MessageConstants.VehicleDetailsLoaded));
        }

        [HttpPost("{id:int}/cancel")]
        public async Task<IActionResult> CancelBooking(int id, [FromBody] BookingCancelRequest request)
        {
            var userId = GetClaimUserId();
            var role = GetClaimUserRole();
            var (cancellationFee, refundAmount) = await _bookingService.CancelBookingAsync(id, userId, role, request.CancellationReason);

            var payload = new
            {
                bookingId = id,
                cancellationFee = cancellationFee,
                refundAmount = refundAmount
            };

            return Ok(ApiResponse<object>.Ok(payload, MessageConstants.BookingCancelledSuccess));
        }

        [HttpPost("{id:int}/extend")]
        public async Task<IActionResult> ExtendBooking(int id, [FromBody] BookingExtendRequest request)
        {
            var userId = GetClaimUserId();
            var updatedBooking = await _bookingService.ExtendBookingAsync(id, userId, request);
            return Ok(ApiResponse<Booking>.Ok(updatedBooking, MessageConstants.BookingExtendedSuccess));
        }

        [HttpGet("all")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> GetAllBookingsForAdmin(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 10,
            [FromQuery] string? search = null,
            [FromQuery] string? status = null,
            [FromQuery] int? locationId = null,
            [FromQuery] string? sortField = null,
            [FromQuery] string? sortDir = null)
        {
            var paged = await _bookingService.GetAdminBookingsPagedAsync(
                page,
                pageSize,
                search,
                status,
                locationId,
                sortField,
                sortDir);

            return Ok(ApiResponse<PagedResult<Booking>>.Ok(paged, MessageConstants.VehicleListLoaded));
        }

        [HttpPut("{id:int}/status")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> UpdateStatusByAdmin(int id, [FromQuery] string status)
        {
            if (string.IsNullOrWhiteSpace(status))
            {
                return BadRequest(ApiResponse<object>.Fail(MessageConstants.ValidationSummaryError));
            }

            var updated = await _bookingService.UpdateBookingStatusByAdminAsync(id, status.Trim());
            if (!updated)
            {
                throw new NotFoundException(MessageConstants.BookingNotFound);
            }

            return Ok(ApiResponse<object>.Ok(new { bookingId = id, status = status.Trim() }, MessageConstants.BookingConfirmedSuccess));
        }

        #endregion

        #region Functions

        private int GetClaimUserId()
        {
            var claimValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(claimValue, out var userId) || userId <= 0)
            {
                throw new UnauthorizedAccessException(MessageConstants.UnauthorizedAccess);
            }

            return userId;
        }

        private string GetClaimUserRole()
        {
            return User.FindFirstValue(ClaimTypes.Role) ?? "Customer";
        }

        #endregion
    }
}
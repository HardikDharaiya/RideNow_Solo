using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using API.Filters;
using Repositories.Interfaces;
using Repositories.Models;

namespace API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class ReviewController : ControllerBase
    {
        #region Variable Declaration

        private readonly IReviewRepository _reviewRepository;
        private readonly IBookingRepository _bookingRepository;

        #endregion

        #region Common

        public ReviewController(
            IReviewRepository reviewRepository,
            IBookingRepository bookingRepository)
        {
            _reviewRepository = reviewRepository;
            _bookingRepository = bookingRepository;
        }

        #endregion

        #region Events

        [HttpGet("vehicle/{vehicleId:int}")]
        [AllowAnonymous]
        public async Task<IActionResult> GetByVehicle(int vehicleId)
        {
            var reviews = await _reviewRepository.GetByVehicleIdAsync(vehicleId);
            return Ok(ApiResponse<List<Review>>.Ok(reviews, MessageConstants.ReviewListLoaded));
        }

        [HttpGet("recent")]
        [AllowAnonymous]
        public async Task<IActionResult> GetRecentTestimonials([FromQuery] int limit = 6)
        {
            var reviews = await _reviewRepository.GetRecentTestimonialsAsync(limit);
            return Ok(ApiResponse<List<Review>>.Ok(reviews, MessageConstants.ReviewListLoaded));
        }

        [HttpPost]
        [Authorize]
        [ServiceFilter(typeof(AuditLogFilter))]
        public async Task<IActionResult> SubmitReview([FromBody] Review review)
        {
            var userId = GetClaimUserId();

            var booking = await _bookingRepository.GetByIdAsync(review.CBookingId, userId);
            if (booking == null || !string.Equals(booking.CStatus, "Completed", StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest(ApiResponse<object>.Fail(MessageConstants.ReviewNotEligible));
            }

            if (await _reviewRepository.ExistsForBookingAsync(review.CBookingId))
            {
                return Conflict(ApiResponse<object>.Fail(MessageConstants.ReviewAlreadySubmitted));
            }

            review.CUserId = userId;
            review.CVehicleId = booking.CVehicleId;

            var reviewId = await _reviewRepository.CreateAsync(review);
            review.CReviewId = reviewId;

            return StatusCode(StatusCodes.Status201Created, ApiResponse<Review>.Ok(review, MessageConstants.ReviewSubmittedSuccess));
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

        #endregion
    }
}
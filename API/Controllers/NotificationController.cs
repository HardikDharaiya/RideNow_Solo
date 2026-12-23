using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Repositories.Interfaces;
using Repositories.Models;

namespace API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class NotificationController : ControllerBase
    {
        #region Variable Declaration

        private readonly INotificationRepository _notificationRepository;

        #endregion

        #region Common

        public NotificationController(INotificationRepository notificationRepository)
        {
            _notificationRepository = notificationRepository;
        }

        #endregion

        #region Events

        [HttpGet]
        public async Task<IActionResult> GetMyNotifications(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 15,
            [FromQuery] bool? unreadOnly = null)
        {
            var userId = GetClaimUserId();
            var role = GetClaimUserRole();
            var paged = await _notificationRepository.GetPagedForUserAsync(userId, role, page, pageSize, unreadOnly);
            return Ok(ApiResponse<PagedResult<Notification>>.Ok(paged, MessageConstants.NotificationListLoaded));
        }

        [HttpGet("unread-count")]
        public async Task<IActionResult> GetUnreadCount()
        {
            var userId = GetClaimUserId();
            var role = GetClaimUserRole();
            var count = await _notificationRepository.GetUnreadCountAsync(userId, role);
            return Ok(ApiResponse<int>.Ok(count, MessageConstants.NotificationListLoaded));
        }

        [HttpPut("{id:int}/read")]
        public async Task<IActionResult> MarkRead(int id)
        {
            var userId = GetClaimUserId();
            var role = GetClaimUserRole();
            await _notificationRepository.MarkAsReadAsync(id, userId, role);
            return Ok(ApiResponse<object>.Ok(new { notificationId = id, isRead = true }, MessageConstants.NotificationMarkedRead));
        }

        [HttpPut("read-all")]
        public async Task<IActionResult> MarkAllRead()
        {
            var userId = GetClaimUserId();
            var role = GetClaimUserRole();
            var updatedCount = await _notificationRepository.MarkAllAsReadAsync(userId, role);
            return Ok(ApiResponse<object>.Ok(new { markedCount = updatedCount }, MessageConstants.NotificationMarkedRead));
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
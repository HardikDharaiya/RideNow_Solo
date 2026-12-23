using System;
using System.Threading.Tasks;
using Repositories.Models;

namespace Repositories.Interfaces
{
    public interface INotificationRepository
    {
        #region Functions

        Task<int> CreateAsync(Notification notification);

        Task<PagedResult<Notification>> GetPagedForUserAsync(int userId, string userRole, int page, int pageSize, bool? unreadOnly);

        Task<int> GetUnreadCountAsync(int userId, string userRole);

        Task<bool> MarkAsReadAsync(int notificationId, int userId, string userRole);

        Task<int> MarkAllAsReadAsync(int userId, string userRole);

        #endregion
    }
}
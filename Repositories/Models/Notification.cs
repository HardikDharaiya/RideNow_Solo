using System;
using System.ComponentModel.DataAnnotations;

namespace Repositories.Models
{
    public class Notification
    {
        #region Variable Declaration

        [Key]
        public int CNotificationId { get; set; }

        public int? CUserId { get; set; }

        [Required]
        [StringLength(20)]
        public string CTargetRole { get; set; } = "Customer";

        [Required]
        [StringLength(40)]
        public string CEventType { get; set; } = string.Empty;

        [Required]
        [StringLength(120, MinimumLength = 3)]
        public string CTitle { get; set; } = string.Empty;

        [Required]
        [StringLength(400, MinimumLength = 5)]
        public string CMessage { get; set; } = string.Empty;

        public bool CIsRead { get; set; }

        public DateTime CCreatedAt { get; set; } = DateTime.UtcNow;

        #endregion
    }
}
using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Repositories.Models
{
    public class AuditLog
    {
        #region Variable Declaration

        [Key]
        public int CAuditLogId { get; set; }

        public int? CUserId { get; set; }

        [Required]
        [StringLength(80)]
        public string CAction { get; set; } = string.Empty;

        [Required]
        [StringLength(60)]
        public string CEntityName { get; set; } = string.Empty;

        [StringLength(40)]
        public string? CEntityId { get; set; }

        public string? COldValues { get; set; }

        public string? CNewValues { get; set; }

        [StringLength(45)]
        public string? CIpAddress { get; set; }

        [StringLength(64)]
        public string? CCorrelationId { get; set; }

        public DateTime CCreatedAt { get; set; } = DateTime.UtcNow;

        [NotMapped]
        public string? UserFullName { get; set; }

        [NotMapped]
        public string? UserEmail { get; set; }

        #endregion
    }
}
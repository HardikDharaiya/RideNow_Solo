using System;
using System.ComponentModel.DataAnnotations;

namespace Repositories.Models
{
    public class RefreshToken
    {
        #region Variable Declaration

        [Key]
        public int CRefreshTokenId { get; set; }

        [Required]
        public int CUserId { get; set; }

        [Required]
        [StringLength(128)]
        public string CTokenHash { get; set; } = string.Empty;

        public DateTime CExpiresAt { get; set; }

        public DateTime CCreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? CRevokedAt { get; set; }

        [StringLength(128)]
        public string? CReplacedByTokenHash { get; set; }

        [StringLength(45)]
        public string? CCreatedByIp { get; set; }

        #endregion

        #region Functions

        public bool IsActive()
        {
            return CRevokedAt == null && DateTime.UtcNow < CExpiresAt;
        }

        #endregion
    }
}
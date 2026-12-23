using System;
using System.ComponentModel.DataAnnotations;

namespace Repositories.Models
{
    public class Promotion
    {
        #region Variable Declaration

        [Key]
        public int CPromotionId { get; set; }

        [Required]
        [StringLength(30, MinimumLength = 3)]
        public string CPromoCode { get; set; } = string.Empty;

        [Required]
        [StringLength(200, MinimumLength = 5)]
        public string CDescription { get; set; } = string.Empty;

        [Range(1.00, 50.00)]
        public decimal CDiscountPercent { get; set; }

        [Range(0.00, 100000.00)]
        public decimal CMaxDiscountAmount { get; set; }

        [Range(0.00, 500000.00)]
        public decimal CMinBookingAmount { get; set; }

        public DateTime CValidFrom { get; set; } = DateTime.UtcNow;

        public DateTime CValidTo { get; set; } = DateTime.UtcNow.AddMonths(3);

        [Range(1, 100000)]
        public int CUsageLimit { get; set; } = 500;

        public int CUsedCount { get; set; }

        public bool CIsActive { get; set; } = true;

        #endregion
    }
}
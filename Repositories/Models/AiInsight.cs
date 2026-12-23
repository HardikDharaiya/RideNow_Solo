using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Repositories.Models
{
    public class AiInsight
    {
        #region Variable Declaration

        [Key]
        public int CAiInsightId { get; set; }

        [Required]
        public int CCategoryId { get; set; }

        [Required]
        [StringLength(30)]
        public string CInsightType { get; set; } = "DynamicPricing";

        [Range(0.80, 1.60)]
        public decimal CRecommendedMultiplier { get; set; } = 1.00m;

        [Range(0.00, 500000.00)]
        public decimal CRecommendedDailyRate { get; set; }

        [Range(0.00, 100.00)]
        public decimal CPredictedDemandScore { get; set; }

        [Range(0.00, 100.00)]
        public decimal CMapePercent { get; set; }

        [Required]
        public string CRationale { get; set; } = string.Empty;

        [Required]
        public string CAllocationAdvice { get; set; } = string.Empty;

        [Required]
        [StringLength(20)]
        public string CSource { get; set; } = "nvidia-nim";

        public string CPayloadJson { get; set; } = "{}";

        [Required]
        [StringLength(20)]
        public string CStatus { get; set; } = "Pending";

        public int? CDecidedByUserId { get; set; }

        public DateTime? CDecidedAt { get; set; }

        public DateTime CCreatedAt { get; set; } = DateTime.UtcNow;

        [NotMapped]
        public string? CategoryName { get; set; }

        [NotMapped]
        public decimal CurrentBaseDailyRate { get; set; }

        [NotMapped]
        public string? DecidedByAdminName { get; set; }

        #endregion
    }
}
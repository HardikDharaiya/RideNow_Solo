using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Repositories.Models
{
    public class PricingRule
    {
        #region Variable Declaration

        [Key]
        public int CPricingRuleId { get; set; }

        public int? CCategoryId { get; set; }

        [Required]
        [StringLength(100, MinimumLength = 3)]
        public string CRuleName { get; set; } = string.Empty;

        [Required]
        [StringLength(30)]
        public string CRuleType { get; set; } = "Demand";

        [Range(0.50, 2.50)]
        public decimal CMultiplier { get; set; } = 1.00m;

        public DateTime? CStartDate { get; set; }

        public DateTime? CEndDate { get; set; }

        public int? CMinDurationDays { get; set; }

        [Range(1, 100)]
        public int CPriority { get; set; } = 1;

        public bool CIsActive { get; set; } = true;

        public DateTime CCreatedAt { get; set; } = DateTime.UtcNow;

        [NotMapped]
        public string? CategoryName { get; set; }

        #endregion
    }
}
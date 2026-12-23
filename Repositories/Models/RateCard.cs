using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Repositories.Models
{
    public class RateCard
    {
        #region Variable Declaration

        [Key]
        public int CRateCardId { get; set; }

        [Required]
        public int CCategoryId { get; set; }

        [Range(1.00, 100000.00)]
        public decimal CHourlyRate { get; set; }

        [Range(1.00, 500000.00)]
        public decimal CDailyRate { get; set; }

        [Range(1.00, 2000000.00)]
        public decimal CWeeklyRate { get; set; }

        [Range(0.00, 5000.00)]
        public decimal CExtraKmRate { get; set; } = 12.00m;

        [Range(1, 5000)]
        public int CIncludedKmPerDay { get; set; } = 250;

        public DateTime CUpdatedAt { get; set; } = DateTime.UtcNow;

        [NotMapped]
        public string? CategoryName { get; set; }

        #endregion
    }
}
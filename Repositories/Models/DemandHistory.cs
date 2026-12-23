using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Repositories.Models
{
    public class DemandHistory
    {
        #region Variable Declaration

        [Key]
        public int CDemandHistoryId { get; set; }

        [Required]
        public int CCategoryId { get; set; }

        public DateTime CDemandDate { get; set; }

        [Range(0, 10000)]
        public int CBookingCount { get; set; }

        [Range(0.00, 100.00)]
        public decimal CUtilizationPercent { get; set; }

        [Range(0.00, 500000.00)]
        public decimal CAvgDailyRate { get; set; }

        public bool CIsWeekend { get; set; }

        public bool CIsFestival { get; set; }

        [NotMapped]
        public string? CategoryName { get; set; }

        #endregion
    }
}
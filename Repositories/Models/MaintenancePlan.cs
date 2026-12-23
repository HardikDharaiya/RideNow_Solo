using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Repositories.Models
{
    public class MaintenancePlan
    {
        #region Variable Declaration

        [Key]
        public int CMaintenancePlanId { get; set; }

        [Required]
        public int CCategoryId { get; set; }

        [Required]
        [StringLength(100, MinimumLength = 3)]
        public string CPlanName { get; set; } = string.Empty;

        [Range(1000, 100000)]
        public int CIntervalKm { get; set; } = 10000;

        [Range(30, 730)]
        public int CIntervalDays { get; set; } = 180;

        [Range(0.00, 500000.00)]
        public decimal CEstimatedCost { get; set; }

        public string CChecklistJson { get; set; } = "[]";

        public bool CIsActive { get; set; } = true;

        [NotMapped]
        public string? CategoryName { get; set; }

        #endregion
    }
}
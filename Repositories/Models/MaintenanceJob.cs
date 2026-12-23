using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Repositories.Models
{
    public class MaintenanceJob
    {
        #region Variable Declaration

        [Key]
        public int CMaintenanceJobId { get; set; }

        [Required]
        public int CVehicleId { get; set; }

        public int? CMaintenancePlanId { get; set; }

        [Required]
        [StringLength(30)]
        public string CJobType { get; set; } = "Preventative";

        [Required]
        [StringLength(300, MinimumLength = 5)]
        public string CDescription { get; set; } = string.Empty;

        public DateTime CScheduledDate { get; set; } = DateTime.UtcNow.Date;

        public DateTime? CCompletedDate { get; set; }

        [Range(0, 1000000)]
        public int COdometerAtService { get; set; }

        [Range(0.00, 1000000.00)]
        public decimal CActualCost { get; set; }

        [Required]
        [StringLength(120, MinimumLength = 3)]
        public string CWorkshopName { get; set; } = string.Empty;

        [StringLength(20)]
        public string CStatus { get; set; } = "Scheduled";

        public DateTime CCreatedAt { get; set; } = DateTime.UtcNow;

        [NotMapped]
        public string? RegistrationNumber { get; set; }

        [NotMapped]
        public string? VehicleBrand { get; set; }

        [NotMapped]
        public string? VehicleModelName { get; set; }

        [NotMapped]
        public string? PlanName { get; set; }

        #endregion
    }
}
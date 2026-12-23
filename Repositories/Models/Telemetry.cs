using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Repositories.Models
{
    public class Telemetry
    {
        #region Variable Declaration

        [Key]
        public long CTelemetryId { get; set; }

        [Required]
        public int CVehicleId { get; set; }

        public int? CBookingId { get; set; }

        [Range(-90.0, 90.0)]
        public decimal CLatitude { get; set; }

        [Range(-180.0, 180.0)]
        public decimal CLongitude { get; set; }

        [Range(0.00, 300.00)]
        public decimal CSpeedKmh { get; set; }

        [Range(0, 360)]
        public int CHeadingDegrees { get; set; }

        [Range(0, 100)]
        public int CFuelPercent { get; set; } = 100;

        [Range(0, 1000000)]
        public int COdometerKm { get; set; }

        [StringLength(30)]
        public string CStatusFlag { get; set; } = "Normal";

        public DateTime CRecordedAt { get; set; } = DateTime.UtcNow;

        [NotMapped]
        public string? RegistrationNumber { get; set; }

        [NotMapped]
        public string? VehicleBrand { get; set; }

        [NotMapped]
        public string? VehicleModelName { get; set; }

        [NotMapped]
        public string? VehicleStatus { get; set; }

        [NotMapped]
        public string? CategoryName { get; set; }

        [NotMapped]
        public string? CurrentCity { get; set; }

        #endregion
    }
}
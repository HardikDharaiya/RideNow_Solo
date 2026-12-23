using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http;

namespace Repositories.Models
{
    public class Vehicle
    {
        #region Variable Declaration

        [Key]
        public int CVehicleId { get; set; }

        [Required]
        [Range(1, int.MaxValue)]
        public int CCategoryId { get; set; }

        [Required]
        [Range(1, int.MaxValue)]
        public int CLocationId { get; set; }

        [Required(ErrorMessage = MessageConstants.RequiredRegistrationPlate)]
        [RegularExpression(@"^[A-Z]{2}-[0-9]{2}-[A-Z]{1,2}-[0-9]{4}$", ErrorMessage = MessageConstants.FormatRegistrationPlate)]
        [StringLength(20)]
        public string CRegistrationNumber { get; set; } = string.Empty;

        [Required]
        [StringLength(60, MinimumLength = 2)]
        public string CBrand { get; set; } = string.Empty;

        [Required]
        [StringLength(80, MinimumLength = 1)]
        public string CModelName { get; set; } = string.Empty;

        [Range(2018, 2030)]
        public int CManufactureYear { get; set; } = DateTime.UtcNow.Year;

        [Required]
        [StringLength(40, MinimumLength = 2)]
        public string CColor { get; set; } = string.Empty;

        [Required]
        [StringLength(20)]
        public string CStatus { get; set; } = "Available";

        [Range(0, 1000000)]
        public int CMileageKm { get; set; }

        [Range(0, 1000000)]
        public int CLastServiceMileageKm { get; set; }

        public DateTime CLastServiceDate { get; set; } = DateTime.UtcNow.Date;

        [Range(0, 100)]
        public int CFuelPercent { get; set; } = 100;

        [StringLength(255)]
        public string? CPrimaryImage { get; set; }

        public string CSpecs { get; set; } = "{}";

        public string CFeatures { get; set; } = "[]";

        public bool CIsActive { get; set; } = true;

        public DateTime CCreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime CUpdatedAt { get; set; } = DateTime.UtcNow;

        [NotMapped]
        public string? CategoryName { get; set; }

        [NotMapped]
        public string? LocationName { get; set; }

        [NotMapped]
        public string? City { get; set; }

        [NotMapped]
        public decimal HourlyRate { get; set; }

        [NotMapped]
        public decimal DailyRate { get; set; }

        [NotMapped]
        public decimal WeeklyRate { get; set; }

        [NotMapped]
        public decimal ExtraKmRate { get; set; }

        [NotMapped]
        public int IncludedKmPerDay { get; set; }

        [NotMapped]
        public decimal DepositPercent { get; set; }

        [NotMapped]
        public decimal AvgRating { get; set; }

        [NotMapped]
        public int ReviewCount { get; set; }

        [NotMapped]
        public List<VehicleImage> GalleryImages { get; set; } = new List<VehicleImage>();

        [NotMapped]
        [JsonIgnore]
        public IFormFile? PrimaryImageFile { get; set; }

        #endregion
    }
}
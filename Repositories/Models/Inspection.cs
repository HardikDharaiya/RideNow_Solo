using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http;

namespace Repositories.Models
{
    public class Inspection
    {
        #region Variable Declaration

        [Key]
        public int CInspectionId { get; set; }

        [Required]
        public int CBookingId { get; set; }

        [Required]
        public int CVehicleId { get; set; }

        public int CInspectedByUserId { get; set; }

        [Required]
        [StringLength(20)]
        public string CInspectionType { get; set; } = "CheckOut";

        [Range(0, 1000000)]
        public int COdometerKm { get; set; }

        [Range(0, 100)]
        public int CFuelPercent { get; set; } = 100;

        public string CDamageList { get; set; } = "[]";

        public string CPhotoFiles { get; set; } = "[]";

        [Range(0.00, 1000000.00)]
        public decimal CEstimatedRepairTotal { get; set; }

        [StringLength(400)]
        public string? CNotes { get; set; }

        public DateTime CCreatedAt { get; set; } = DateTime.UtcNow;

        [NotMapped]
        public string? BookingReference { get; set; }

        [NotMapped]
        public string? RegistrationNumber { get; set; }

        [NotMapped]
        public string? VehicleTitle { get; set; }

        [NotMapped]
        public string? InspectorName { get; set; }

        [NotMapped]
        [JsonIgnore]
        public List<IFormFile>? UploadedPhotos { get; set; }

        #endregion
    }
}
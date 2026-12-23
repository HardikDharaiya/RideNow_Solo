using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http;

namespace Repositories.Models
{
    public class VehicleImage
    {
        #region Variable Declaration

        [Key]
        public int CVehicleImageId { get; set; }

        [Required]
        public int CVehicleId { get; set; }

        [Required]
        [StringLength(255)]
        public string CImagePath { get; set; } = string.Empty;

        [StringLength(120)]
        public string? CCaption { get; set; }

        [Range(1, 50)]
        public int CSortOrder { get; set; } = 1;

        public DateTime CCreatedAt { get; set; } = DateTime.UtcNow;

        [NotMapped]
        [JsonIgnore]
        public IFormFile? ImageFile { get; set; }

        #endregion
    }
}